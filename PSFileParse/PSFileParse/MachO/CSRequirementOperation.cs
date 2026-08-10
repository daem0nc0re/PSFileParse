using PSFileParse.Auxiliary;
using System;
using System.Text;

namespace PSFileParse.MachO
{
    public sealed class CSRequirementOperation
    {
        public UInt32 Index { get; }
        public CSRequirementExprOperation Expr { get; }
        public Object /* CSCertIndex */ CertIndex { get; }
        public String Operand1 { get; }
        public Object /* CSRequirementMatchOperation */ Match { get; }
        public String Operand2 { get; }


        internal CSRequirementOperation(byte[] data, ref UInt32 offset, UInt32 index)
        {
            Index = index;
            Expr = (CSRequirementExprOperation)BinaryHelper.ToUInt32Big(data, offset);
            offset += 4u;

            if (Expr == CSRequirementExprOperation.Ident)
            {
                var length = BinaryHelper.ToUInt32Big(data, offset);
                Operand1 = String.Format("\"{0}\"", BinaryHelper.GetUTF8String(data, offset + 4u, length));
                offset += ((length + 7u) & 0xFFFFFFFCu);
            }
            else if (Expr == CSRequirementExprOperation.AnchorHash)
            {
                var length = BinaryHelper.ToUInt32Big(data, offset + 4u);
                var hex_builder = new StringBuilder();
                CertIndex = (CSCertIndex)BinaryHelper.ToUInt32Big(data, offset);

                for (var oft = 0u; oft < length; oft++)
                    hex_builder.AppendFormat("{0:x2}", data[offset + 8u + oft]);

                Operand1 = String.Format("H\"{0}\"", hex_builder.ToString());
                offset += length + 8u;
            }
            else if (Expr == CSRequirementExprOperation.CDHash)
            {
                var hex_builder = new StringBuilder();
                var length = BinaryHelper.ToUInt32Big(data, offset);

                for (var oft = 0u; oft < length; oft++)
                    hex_builder.AppendFormat("{0:x2}", data[offset + 4u + oft]);

                Operand1 = String.Format("H\"{0}\"", hex_builder.ToString());
                offset += length + 4u;
            }
            else if ((Expr == CSRequirementExprOperation.InfoKeyField) ||
                (Expr == CSRequirementExprOperation.EntitlementField))
            {
                var length = BinaryHelper.ToUInt32Big(data, offset);
                var match_offset = ((offset + length + 7u) & 0xFFFFFFFCu);
                Operand1 = String.Format("[\"{0}\"]", BinaryHelper.GetUTF8String(data, offset + 4u, length));
                Match = (CSRequirementMatchOperation)BinaryHelper.ToUInt32Big(data, match_offset);
                offset = match_offset + 4u;
            }
            else if (Expr == CSRequirementExprOperation.CertField)
            {
                var length = BinaryHelper.ToUInt32Big(data, offset + 4u);
                var match_offset = ((offset + length + 11u) & 0xFFFFFFFCu);
                CertIndex = (CSCertIndex)BinaryHelper.ToUInt32Big(data, offset);
                Operand1 = String.Format("[{0}]", BinaryHelper.GetUTF8String(data, offset + 8u, length));
                Match = (CSRequirementMatchOperation)BinaryHelper.ToUInt32Big(data, match_offset);
                offset = match_offset + 4u;
            }
            else if (Expr == CSRequirementExprOperation.TrustedCert)
            {
                CertIndex = (CSCertIndex)BinaryHelper.ToUInt32Big(data, offset);
                offset += 4u;
            }
            else if ((Expr == CSRequirementExprOperation.CertGeneric) ||
                (Expr == CSRequirementExprOperation.CertPolicy))
            {
                var length = BinaryHelper.ToUInt32Big(data, offset + 4u);
                var match_offset = ((offset + length + 11u) & 0xFFFFFFFCu);
                CertIndex = (CSCertIndex)BinaryHelper.ToUInt32Big(data, offset);
                Operand1 = String.Format("[{0}.{1}]",
                    (Expr == CSRequirementExprOperation.CertPolicy) ? "policy" : "field",
                    BinaryHelper.GetOIDString(data, offset + 8u, length));
                Match = (CSRequirementMatchOperation)BinaryHelper.ToUInt32Big(data, match_offset);
                offset = match_offset + 4u;
            }

            if ((Match != null) &&
                ((CSRequirementMatchOperation)Match != CSRequirementMatchOperation.Exists))
            {
                var match = (CSRequirementMatchOperation)Match;
                var length = BinaryHelper.ToUInt32Big(data, offset);
                var str = BinaryHelper.GetUTF8String(data, offset + 4u, length);
                offset += ((length + 7u) & 0xFFFFFFFCu);

                if (match == CSRequirementMatchOperation.Contains)
                    Operand2 = String.Format("\"*{0}*\"", str);
                else if (match == CSRequirementMatchOperation.BeginsWith)
                    Operand2 = String.Format("\"{0}*\"", str);
                else if (match == CSRequirementMatchOperation.EndsWith)
                    Operand2 = String.Format("\"*{0}\"", str);
                else
                    Operand2 = String.Format("\"{0}\"", str);
            }
        }


        public override String ToString()
        {
            return String.Format("@{{Expr={0}; CertIndex={1}; Operand1={2}; Match={3}; Operand2={4}}}",
                Expr,
                CertIndex,
                Operand1,
                Match,
                Operand2);
        }
    }
}
