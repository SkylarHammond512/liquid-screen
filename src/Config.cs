// Loads and saves the good area and the on/off settings.

using System;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace LiquidScreen
{
    class Config
    {
        public string Monitor = "";
        public double L = 0, T = 0, R = 1, B = 1;   // good area, as fractions of the monitor
        public bool On = true, Fullscreen = true, Mouse = true;
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiquidScreen"); } }
        static string FilePath { get { return Path.Combine(Dir, "config.txt"); } }

        public static Config Load()
        {
            Config c = new Config();
            try
            {
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i), v = line.Substring(i + 1);
                    if (k == "monitor") c.Monitor = v;
                    else if (k == "left") c.L = Num(v);
                    else if (k == "top") c.T = Num(v);
                    else if (k == "right") c.R = Num(v);
                    else if (k == "bottom") c.B = Num(v);
                    else if (k == "on") c.On = v == "1";
                    else if (k == "fullscreen") c.Fullscreen = v == "1";
                    else if (k == "mouse") c.Mouse = v == "1";
                }
            }
            catch { return new Config(); }
            return c;
        }
        static double Num(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
        static string Str(double d) { return d.ToString("R", CultureInfo.InvariantCulture); }
        public void Save()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(FilePath, new string[] {
                "monitor=" + Monitor, "left=" + Str(L), "top=" + Str(T), "right=" + Str(R), "bottom=" + Str(B),
                "on=" + (On ? "1" : "0"), "fullscreen=" + (Fullscreen ? "1" : "0"), "mouse=" + (Mouse ? "1" : "0") });
        }
        public Rectangle Good(Rectangle m)
        {
            return Rectangle.FromLTRB(m.Left + (int)Math.Round(L * m.Width), m.Top + (int)Math.Round(T * m.Height),
                                      m.Left + (int)Math.Round(R * m.Width), m.Top + (int)Math.Round(B * m.Height));
        }
    }
}
