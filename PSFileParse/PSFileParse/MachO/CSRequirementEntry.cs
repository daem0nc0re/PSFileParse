using PSFileParse.Auxiliary;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PSFileParse.MachO
{
    public sealed class CSRequirementEntry
    {
        public UInt32 Index { get; }
        public CSRequirementType Type { get; }
        public UInt32 Offset { get; }
        public CSMagic Magic { get; }
        public UInt32 Length { get; }
        public CSRequirementKind Kind { get; }
        public byte[] OpCode { get; }
        public CSRequirementOperation[] Operations { get; }
        public String Expression { get; }


        public CSRequirementEntry(
            byte[] filebytes,
            UInt32 offset,
            UInt32 index,
            UInt32 superblob_base)
        {
            Index = index;
            Type = (CSRequirementType)BinaryHelper.ToUInt32Big(filebytes, offset);
            Offset = BinaryHelper.ToUInt32Big(filebytes, offset + 4);
            Magic = (CSMagic)BinaryHelper.ToUInt32Big(filebytes, superblob_base + Offset);
            Length = BinaryHelper.ToUInt32Big(filebytes, superblob_base + Offset + 4);
            Kind = (CSRequirementKind)BinaryHelper.ToUInt32Big(filebytes, superblob_base + Offset + 8);
            OpCode = new byte[Length - 12];
            Array.Copy(filebytes, superblob_base + Offset + 12, OpCode, 0, OpCode.Length);

            if (Length > 0)
            {
                var ops = new List<CSRequirementOperation>();
                var i = 0u;
                var oft = 0u;

                while (oft < OpCode.Length)
                {
                    var op = new CSRequirementOperation(OpCode, ref oft, i++);
                    ops.Add(op);
                }

                Operations = ops.ToArray();

                Expression = String.Format("{0} => {1}",
                    Type.ToString().ToLower(),
                    GetExpression(Operations));
            }
        }


        public override String ToString()
        {
            return String.Format("@{{Type={0}; Offset={1}; Magic={2}; Length={3}; Kind={4}; OpCode={5}; Operations={6}}}",
                Type,
                Offset,
                Magic,
                Length,
                Kind,
                OpCode,
                Operations);
        }


        internal static String GetExpression(CSRequirementEntry req)
        {
            return String.Format("{0} => {1}",
                req.Type.ToString().ToLower(),
                GetExpression(req.Operations));
        }


        internal static String GetExpression(CSRequirementOperation[] operations)
        {
            var expr_stack = new Stack<String>();
            var logical_count = 0;

            foreach (var op in operations)
            {
                if ((op.Expr == CSRequirementExprOperation.And) ||
                    (op.Expr == CSRequirementExprOperation.Or) ||
                    (op.Expr == CSRequirementExprOperation.Not))
                {
                    expr_stack.Push(op.Expr.ToString().ToLower());
                    logical_count++;
                }
                else if (op.Expr == CSRequirementExprOperation.Ident)
                {
                    expr_stack.Push(String.Format("identifier {0}", op.Operand1));
                }
                else if (op.Expr == CSRequirementExprOperation.AppleAnchor)
                {
                    expr_stack.Push("anchor apple");
                }
                else if (op.Expr == CSRequirementExprOperation.AnchorHash)
                {
                    expr_stack.Push(String.Format("anchor {0}", op.Operand1));
                }
                else if (op.Expr == CSRequirementExprOperation.CDHash)
                {
                    expr_stack.Push(String.Format("cdhash {0}", op.Operand1));
                }
                else if (op.Expr == CSRequirementExprOperation.InfoKeyField)
                {
                    expr_stack.Push(ParseMatchExpression(
                        "info",
                        (CSRequirementMatchOperation)op.Match,
                        op.Operand1,
                        op.Operand2));
                }
                else if ((op.Expr == CSRequirementExprOperation.CertField) ||
                    (op.Expr == CSRequirementExprOperation.CertGeneric) ||
                    (op.Expr == CSRequirementExprOperation.CertPolicy))
                {
                    expr_stack.Push(ParseMatchExpression(
                        "certificate",
                        (CSRequirementMatchOperation)op.Match,
                        String.Format("{0} {1}", ((CSCertIndex)op.CertIndex).ToString().ToLower(), op.Operand1),
                        op.Operand2));
                }
                else if (op.Expr == CSRequirementExprOperation.TrustedCert)
                {
                    expr_stack.Push(String.Format("certificate {0} trusted",
                        ((CSCertIndex)op.CertIndex).ToString().ToLower()));
                }
                else if (op.Expr == CSRequirementExprOperation.TrustedCerts)
                {
                    expr_stack.Push("anchor trusted");
                }
                else if (op.Expr == CSRequirementExprOperation.AppleGenericAnchor)
                {
                    expr_stack.Push("anchor apple generic");
                }
                else if (op.Expr == CSRequirementExprOperation.EntitlementField)
                {
                    expr_stack.Push(ParseMatchExpression(
                        "entitlement",
                        (CSRequirementMatchOperation)op.Match,
                        op.Operand1,
                        op.Operand2));
                }

                while (logical_count > 0)
                {
                    if (expr_stack.Count > 2) // and, or, not
                    {
                        var expr1 = expr_stack.Pop();
                        var expr2 = expr_stack.Pop();
                        var expr3 = expr_stack.Pop();

                        if ((expr2 == "not") &&
                            ((expr1 != "not") && (expr1 != "and") && (expr1 != "or")))
                        {
                            if (Regex.IsMatch(expr1, " (and|or) ") || Regex.IsMatch(expr1, "! "))
                                expr2 = String.Format("! ({0})", expr1);
                            else
                                expr2 = String.Format("! {0}", expr1);

                            expr_stack.Push(expr3);
                            expr_stack.Push(expr2);
                            logical_count--;
                        }
                        else if (((expr3 == "and") || (expr3 == "or")) &&
                            ((expr2 != "not") && (expr2 != "and") && (expr2 != "or")) &&
                            ((expr1 != "not") && (expr1 != "and") && (expr1 != "or")))
                        {
                            if (Regex.IsMatch(expr1, " (and|or) ") || Regex.IsMatch(expr1, "! "))
                                expr1 = String.Format("({0})", expr1);
                            else
                                expr1 = String.Format("{0}", expr1);

                            if (Regex.IsMatch(expr2, " (and|or) ") || Regex.IsMatch(expr2, "! "))
                                expr2 = String.Format("({0})", expr2);
                            else
                                expr2 = String.Format("{0}", expr2);

                            expr3 = String.Format("{0} {1} {2}", expr2, expr3, expr1);
                            expr_stack.Push(expr3);
                            logical_count--;
                        }
                        else
                        {
                            expr_stack.Push(expr3);
                            expr_stack.Push(expr2);
                            expr_stack.Push(expr1);
                            break;
                        }
                    }
                    else if (expr_stack.Count > 1) // not
                    {
                        var expr1 = expr_stack.Pop();
                        var expr2 = expr_stack.Pop();

                        if ((expr2 == "not") &&
                            ((expr1 != "not") && (expr1 != "and") && (expr1 != "or")))
                        {
                            if (Regex.IsMatch(expr1, " (and|or) ") || Regex.IsMatch(expr1, "! "))
                                expr2 = String.Format("! ({0})", expr1);
                            else
                                expr2 = String.Format("! {0}", expr1);

                            expr_stack.Push(expr2);
                            logical_count--;
                        }
                        else
                        {
                            expr_stack.Push(expr2);
                            expr_stack.Push(expr1);
                            break;
                        }
                    }
                    else
                    {
                        break;
                    }
                }
            }

            return expr_stack.Pop();
        }


        private static String ParseMatchExpression(
            String prefix,
            CSRequirementMatchOperation match,
            String operand1,
            String operand2)
        {
            String result = null;

            if (match == CSRequirementMatchOperation.Exists)
            {
                result = String.Format("{0} {1} exists", prefix, operand1);
            }
            else if ((match == CSRequirementMatchOperation.Equal) ||
                (match == CSRequirementMatchOperation.Contains) ||
                (match == CSRequirementMatchOperation.BeginsWith) ||
                (match == CSRequirementMatchOperation.EndsWith))
            {
                result = String.Format("{0} {1} = {2}", prefix, operand1, operand2);
            }
            else if (match == CSRequirementMatchOperation.LessThan)
            {
                result = String.Format("{0} {1} < {2}", prefix, operand1, operand2);
            }
            else if (match == CSRequirementMatchOperation.GreaterThan)
            {
                result = String.Format("{0} {1} > {2}", prefix, operand1, operand2);
            }
            else if (match == CSRequirementMatchOperation.LessEqual)
            {
                result = String.Format("{0} {1} <= {2}", prefix, operand1, operand2);
            }
            else if (match == CSRequirementMatchOperation.GreaterEqual)
            {
                result = String.Format("{0} {1} >= {2}", prefix, operand1, operand2);
            }

            return result;
        }
    }
}
