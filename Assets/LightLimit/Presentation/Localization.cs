using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace LightLimit
{
    public sealed class Localization
    {
        readonly Dictionary<string,string> strings = new Dictionary<string,string>();
        public Localization(TextAsset asset)
        {
            foreach (var line in asset.text.Split('\n'))
            { int i = line.IndexOf('='); if (i > 0) strings[line.Substring(0,i).Trim()] = line.Substring(i+1).Trim().Replace("\\n", "\n"); }
        }
        public string this[string key] => strings.TryGetValue(key, out var value) ? value : key;
        public string F(string key, params object[] args) => string.Format(CultureInfo.GetCultureInfo("ru-RU"), this[key], args);
        public static string N(double n)
        {
            string suffix = "";
            if (n >= 1e18) { n/=1e18; suffix=" квн"; } else if(n>=1e15){ n/=1e15; suffix=" квдр"; }
            else if (n >= 1e12) { n /= 1e12; suffix = " трлн"; } else if (n >= 1e9) { n /= 1e9; suffix = " млрд"; }
            else if (n >= 1e6) { n /= 1e6; suffix = " млн"; } else if (n >= 1e4) { n /= 1e3; suffix = " тыс."; }
            return n.ToString(n < 10 && n != System.Math.Floor(n) ? "0.00" : n < 100 && suffix != "" ? "0.0" : "#,0", CultureInfo.GetCultureInfo("ru-RU")) + suffix;
        }
        public static string TimeLeft(double seconds) { int s = (int)System.Math.Ceiling(System.Math.Max(0, seconds)); return s >= 3600 ? $"{s/3600}:{s/60%60:00}:{s%60:00}" : $"{s/60}:{s%60:00}"; }
    }
}
