using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SafeGestures.Core
{
    /// <summary>
    /// Écrivain JSON minimal, insensible à la culture (les nombres utilisent toujours le point décimal,
    /// indispensable sur un poste Windows configuré en français). Utilisé pour l'export LMS et xAPI,
    /// dont le format (clés dynamiques, ordre des clés) dépasse ce que permet JsonUtility.
    /// </summary>
    public sealed class JsonBuilder
    {
        private readonly StringBuilder sb = new StringBuilder();
        private readonly Stack<bool> hasItems = new Stack<bool>();
        private readonly bool pretty;
        private bool afterKey;

        public JsonBuilder(bool pretty = true) { this.pretty = pretty; }

        public JsonBuilder BeginObject() { BeforeValue(); sb.Append('{'); hasItems.Push(false); return this; }
        public JsonBuilder EndObject() { Close('}'); return this; }
        public JsonBuilder BeginArray() { BeforeValue(); sb.Append('['); hasItems.Push(false); return this; }
        public JsonBuilder EndArray() { Close(']'); return this; }

        public JsonBuilder Key(string key)
        {
            BeforeItem();
            sb.Append(Quote(key)).Append(pretty ? ": " : ":");
            afterKey = true;
            return this;
        }

        public JsonBuilder Value(string value) { BeforeValue(); sb.Append(value == null ? "null" : Quote(value)); return this; }
        public JsonBuilder Value(int value) { BeforeValue(); sb.Append(value.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonBuilder Value(bool value) { BeforeValue(); sb.Append(value ? "true" : "false"); return this; }

        public JsonBuilder Value(float value, int decimals)
        {
            BeforeValue();
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
            sb.Append(Math.Round((double)value, decimals).ToString(CultureInfo.InvariantCulture));
            return this;
        }

        /// <summary>Insère un fragment JSON déjà sérialisé.</summary>
        public JsonBuilder Raw(string json) { BeforeValue(); sb.Append(json); return this; }

        public JsonBuilder Prop(string key, string value) => Key(key).Value(value);
        public JsonBuilder Prop(string key, int value) => Key(key).Value(value);
        public JsonBuilder Prop(string key, bool value) => Key(key).Value(value);
        public JsonBuilder Prop(string key, float value, int decimals) => Key(key).Value(value, decimals);

        public override string ToString() => sb.ToString();

        public static string Quote(string s)
        {
            var q = new StringBuilder(s.Length + 2);
            q.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': q.Append("\\\""); break;
                    case '\\': q.Append("\\\\"); break;
                    case '\n': q.Append("\\n"); break;
                    case '\r': q.Append("\\r"); break;
                    case '\t': q.Append("\\t"); break;
                    default:
                        if (c < 0x20) q.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else q.Append(c);
                        break;
                }
            }
            q.Append('"');
            return q.ToString();
        }

        private void BeforeValue()
        {
            if (afterKey) { afterKey = false; return; }
            BeforeItem();
        }

        private void BeforeItem()
        {
            if (hasItems.Count == 0) return;
            if (hasItems.Peek()) sb.Append(',');
            hasItems.Pop();
            hasItems.Push(true);
            NewLine();
        }

        private void Close(char closing)
        {
            bool had = hasItems.Pop();
            if (had) NewLine();
            sb.Append(closing);
        }

        private void NewLine()
        {
            if (!pretty) return;
            sb.Append('\n').Append(' ', hasItems.Count * 2);
        }
    }
}
