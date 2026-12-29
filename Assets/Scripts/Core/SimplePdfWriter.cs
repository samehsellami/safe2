using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Générateur PDF 1.4 autonome (A4, polices standard Helvetica en WinAnsiEncoding pour les accents français).
    /// Suffisant pour le rapport de débriefing et l'attestation, sans dépendance externe.
    /// Coordonnées exprimées depuis le haut de la page, en points (1/72 pouce).
    /// </summary>
    public sealed class SimplePdfWriter
    {
        public const float PageWidth = 595f;
        public const float PageHeight = 842f;

        private static readonly Dictionary<char, string> Cp1252 = new Dictionary<char, string>
        {
            { '€', "\u0080" }, { '‚', "\u0082" }, { '„', "\u0084" }, { '…', "\u0085" }, { '•', "\u0095" },
            { '–', "\u0096" }, { '—', "\u0097" }, { '‘', "\u0091" }, { '’', "\u0092" }, { '“', "\u0093" },
            { '”', "\u0094" }, { 'Œ', "\u008C" }, { 'œ', "\u009C" }, { '™', "\u0099" }, { 'Ÿ', "\u009F" },
            { '≥', ">=" }, { '≤', "<=" }, { '>', "->" }, { '✓', "OK" }, { '×', "x" }, { ' ', " " }, { ' ', " " }
        };

        private readonly List<StringBuilder> pages = new List<StringBuilder>();

        public SimplePdfWriter() { NewPage(); }

        public int PageCount => pages.Count;
        private StringBuilder Current => pages[pages.Count - 1];

        public void NewPage() => pages.Add(new StringBuilder());

        public void Text(float x, float yTop, float size, string text, bool bold = false, Color? color = null)
        {
            var c = color ?? Color.black;
            Current.Append(F(c.r)).Append(' ').Append(F(c.g)).Append(' ').Append(F(c.b)).Append(" rg\n")
                .Append("BT /").Append(bold ? "F2" : "F1").Append(' ').Append(F(size)).Append(" Tf ")
                .Append(F(x)).Append(' ').Append(F(PageHeight - yTop)).Append(" Td (")
                .Append(Escape(text)).Append(") Tj ET\n");
        }

        /// <summary>Texte multiligne avec retour automatique approximatif ; renvoie la position verticale suivante.</summary>
        public float Paragraph(float x, float yTop, float size, string text, int maxCharsPerLine, bool bold = false, Color? color = null)
        {
            float lineHeight = size * 1.35f;
            foreach (var line in Wrap(text ?? string.Empty, maxCharsPerLine))
            {
                Text(x, yTop, size, line, bold, color);
                yTop += lineHeight;
            }
            return yTop;
        }

        public void Rect(float x, float yTop, float width, float height, Color fill)
        {
            Current.Append(F(fill.r)).Append(' ').Append(F(fill.g)).Append(' ').Append(F(fill.b)).Append(" rg\n")
                .Append(F(x)).Append(' ').Append(F(PageHeight - yTop - height)).Append(' ')
                .Append(F(width)).Append(' ').Append(F(height)).Append(" re f\n");
        }

        public void Line(float x1, float y1Top, float x2, float y2Top, Color color, float width = 1f)
        {
            Current.Append(F(color.r)).Append(' ').Append(F(color.g)).Append(' ').Append(F(color.b)).Append(" RG ")
                .Append(F(width)).Append(" w ")
                .Append(F(x1)).Append(' ').Append(F(PageHeight - y1Top)).Append(" m ")
                .Append(F(x2)).Append(' ').Append(F(PageHeight - y2Top)).Append(" l S\n");
        }

        public byte[] Build()
        {
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                null, // Pages, rempli plus bas
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"
            };

            var kids = new StringBuilder();
            for (int i = 0; i < pages.Count; i++)
            {
                int pageObj = 5 + i * 2;
                int contentObj = pageObj + 1;
                if (kids.Length > 0) kids.Append(' ');
                kids.Append(pageObj).Append(" 0 R");
                string content = pages[i].ToString();
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents " + contentObj + " 0 R >>");
                objects.Add("<< /Length " + content.Length + " >>\nstream\n" + content + "\nendstream");
            }
            objects[1] = "<< /Type /Pages /Kids [" + kids + "] /Count " + pages.Count + " >>";

            using (var ms = new MemoryStream())
            {
                Write(ms, "%PDF-1.4\n");
                ms.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' }, 0, 6);

                var offsets = new long[objects.Count];
                for (int i = 0; i < objects.Count; i++)
                {
                    offsets[i] = ms.Position;
                    Write(ms, (i + 1) + " 0 obj\n" + objects[i] + "\nendobj\n");
                }

                long xref = ms.Position;
                var table = new StringBuilder();
                table.Append("xref\n0 ").Append(objects.Count + 1).Append('\n').Append("0000000000 65535 f \n");
                foreach (long off in offsets) table.Append(off.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                table.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n")
                    .Append(xref.ToString(CultureInfo.InvariantCulture)).Append("\n%%EOF\n");
                Write(ms, table.ToString());
                return ms.ToArray();
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllBytes(path, Build());
        }

        /// <summary>Convertit en WinAnsi (caractères &lt; 256) et échappe les délimiteurs PDF.</summary>
        public static string Escape(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                string mapped;
                if (Cp1252.TryGetValue(c, out var m)) mapped = m;
                else if (c == '\n' || c == '\r' || c == '\t') mapped = " ";
                else if (c < 256) mapped = c.ToString();
                else mapped = "?";

                foreach (char mc in mapped)
                {
                    if (mc == '(' || mc == ')' || mc == '\\') sb.Append('\\');
                    sb.Append(mc);
                }
            }
            return sb.ToString();
        }

        public static IEnumerable<string> Wrap(string text, int maxChars)
        {
            maxChars = Mathf.Max(10, maxChars);
            foreach (var paragraph in text.Split('\n'))
            {
                var line = new StringBuilder();
                foreach (var word in paragraph.Split(' '))
                {
                    if (line.Length > 0 && line.Length + 1 + word.Length > maxChars)
                    {
                        yield return line.ToString();
                        line.Clear();
                    }
                    if (line.Length > 0) line.Append(' ');
                    line.Append(word);
                }
                yield return line.ToString();
            }
        }

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static void Write(Stream s, string text)
        {
            // Tous les caractères sont < 256 après Escape : une conversion octet par octet suffit (Latin-1 / WinAnsi).
            var bytes = new byte[text.Length];
            for (int i = 0; i < text.Length; i++) bytes[i] = (byte)(text[i] & 0xFF);
            s.Write(bytes, 0, bytes.Length);
        }
    }
}
