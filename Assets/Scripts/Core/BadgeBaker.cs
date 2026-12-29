using System;
using System.Security.Cryptography;
using System.Text;
using SafeGestures.Data;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Open Badges 2.0 : génère l'image du badge, construit l'assertion JSON-LD et la « cuit » dans le PNG
    /// (chunk iTXt « openbadges »), format reconnu par les plateformes de badges (Badgr, Open Badge Factory…).
    /// </summary>
    public static class BadgeBaker
    {
        private static readonly uint[] CrcTable = BuildCrcTable();

        /// <summary>Image de badge : médaillon vert avec coche blanche.</summary>
        public static byte[] CreateBadgePng(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var outer = new Color32(18, 120, 72, 255);
            var inner = new Color32(36, 168, 102, 255);
            var white = new Color32(255, 255, 255, 255);
            float c = (size - 1) * 0.5f;
            float rOuter = size * 0.48f, rInner = size * 0.40f, stroke = size * 0.055f;
            var a = new Vector2(size * 0.30f, size * 0.52f);
            var b = new Vector2(size * 0.44f, size * 0.36f);
            var d = new Vector2(size * 0.72f, size * 0.66f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x, y);
                    float dist = Vector2.Distance(p, new Vector2(c, c));
                    Color32 col = new Color32(0, 0, 0, 0);
                    if (dist <= rOuter) col = outer;
                    if (dist <= rInner) col = inner;
                    if (dist <= rInner && (DistanceToSegment(p, a, b) < stroke || DistanceToSegment(p, b, d) < stroke)) col = white;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            if (Application.isPlaying) UnityEngine.Object.Destroy(tex); else UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>Insère l'assertion dans un chunk iTXt « openbadges » juste avant IEND.</summary>
        public static byte[] Bake(byte[] png, string assertionJson)
        {
            if (png == null || png.Length < 20) throw new ArgumentException("PNG invalide", nameof(png));
            int iendPos = png.Length - 12;
            if (Encoding.ASCII.GetString(png, iendPos + 4, 4) != "IEND") throw new ArgumentException("Chunk IEND introuvable", nameof(png));

            var data = new System.Collections.Generic.List<byte>();
            data.AddRange(Encoding.ASCII.GetBytes("openbadges"));
            data.Add(0); // fin du mot-clé
            data.Add(0); // pas de compression
            data.Add(0); // méthode de compression
            data.Add(0); // langue vide
            data.Add(0); // mot-clé traduit vide
            data.AddRange(Encoding.UTF8.GetBytes(assertionJson));

            byte[] type = Encoding.ASCII.GetBytes("iTXt");
            var typeAndData = new byte[4 + data.Count];
            Buffer.BlockCopy(type, 0, typeAndData, 0, 4);
            data.CopyTo(typeAndData, 4);
            uint crc = Crc32(typeAndData, 0, typeAndData.Length);

            var result = new byte[png.Length + 12 + data.Count];
            Buffer.BlockCopy(png, 0, result, 0, iendPos);
            int o = iendPos;
            WriteUInt32(result, o, (uint)data.Count); o += 4;
            Buffer.BlockCopy(typeAndData, 0, result, o, typeAndData.Length); o += typeAndData.Length;
            WriteUInt32(result, o, crc); o += 4;
            Buffer.BlockCopy(png, iendPos, result, o, 12);
            return result;
        }

        /// <summary>
        /// Assertion Open Badges 2.0 avec BadgeClass et Profile émetteur intégrés.
        /// Vérification « hosted » : l'assertion doit être publiée à l'URL <paramref name="assertionUrl"/>.
        /// </summary>
        public static string BuildAssertion(string assertionUrl, string learnerId, SharedScoreConfig config,
            DateTime issuedUtc, string evidenceNarrative)
        {
            bool isEmail = learnerId != null && learnerId.Contains("@");
            string salt = Guid.NewGuid().ToString("N").Substring(0, 16);
            string issuerUrl = config.issuerUrl.TrimEnd('/');

            var j = new JsonBuilder();
            j.BeginObject()
                .Prop("@context", "https://w3id.org/openbadges/v2")
                .Prop("type", "Assertion")
                .Prop("id", assertionUrl);
            j.Key("recipient").BeginObject();
            if (isEmail)
            {
                j.Prop("type", "email").Prop("hashed", true).Prop("salt", salt)
                    .Prop("identity", "sha256$" + Sha256Hex(learnerId.Trim().ToLowerInvariant() + salt));
            }
            else
            {
                j.Prop("type", "url").Prop("hashed", false).Prop("identity", issuerUrl + "/learners/" + Uri.EscapeDataString(learnerId ?? "anonyme"));
            }
            j.EndObject();
            j.Key("badge").BeginObject()
                .Prop("type", "BadgeClass")
                .Prop("id", issuerUrl + "/badges/choking_adult.json")
                .Prop("name", config.badgeName)
                .Prop("description", config.badgeDescription)
                .Prop("image", issuerUrl + "/badges/choking_adult.png");
            j.Key("criteria").BeginObject()
                .Prop("narrative", "Score de simulation ≥ " + config.globalPassScore.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                                   + "/100, chaque compétence au-dessus de son seuil et post-test réussi.")
                .EndObject();
            j.Key("issuer").BeginObject()
                .Prop("type", "Profile")
                .Prop("id", issuerUrl + "/issuer.json")
                .Prop("name", config.issuerName)
                .Prop("url", issuerUrl)
                .EndObject();
            j.EndObject();
            j.Prop("issuedOn", ResultExporter.FormatIso(issuedUtc));
            j.Key("evidence").BeginObject().Prop("narrative", evidenceNarrative ?? string.Empty).EndObject();
            j.Key("verification").BeginObject().Prop("type", "hosted").EndObject();
            j.EndObject();
            return j.ToString();
        }

        public static string Sha256Hex(string value)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static uint Crc32(byte[] data, int offset, int length)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = offset; i < offset + length; i++) crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }
            return table;
        }

        private static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + t * ab);
        }
    }
}
