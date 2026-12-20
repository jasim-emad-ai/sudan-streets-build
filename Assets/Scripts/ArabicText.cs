using System.Collections.Generic;
using System.Text;

// Minimal Arabic shaper: maps each letter to its isolated/initial/medial/final
// presentation form (Unicode Arabic Presentation Forms-B) and reverses the run
// so a left-to-right text mesh renders right-to-left. No ligatures, no marks.
public static class ArabicText
{
    static readonly Dictionary<char, string[]> F = new Dictionary<char, string[]>
    {
        {'\u0621', new[]{"\uFE80","","",""}},
        {'\u0622', new[]{"\uFE81","","","\uFE82"}},
        {'\u0623', new[]{"\uFE83","","","\uFE84"}},
        {'\u0624', new[]{"\uFE85","","","\uFE86"}},
        {'\u0625', new[]{"\uFE87","","","\uFE88"}},
        {'\u0626', new[]{"\uFE89","\uFE8B","\uFE8C","\uFE8A"}},
        {'\u0627', new[]{"\uFE8D","","","\uFE8E"}},
        {'\u0628', new[]{"\uFE8F","\uFE91","\uFE92","\uFE90"}},
        {'\u0629', new[]{"\uFE93","","","\uFE94"}},
        {'\u062A', new[]{"\uFE95","\uFE97","\uFE98","\uFE96"}},
        {'\u062B', new[]{"\uFE99","\uFE9B","\uFE9C","\uFE9A"}},
        {'\u062C', new[]{"\uFE9D","\uFE9F","\uFEA0","\uFE9E"}},
        {'\u062D', new[]{"\uFEA1","\uFEA3","\uFEA4","\uFEA2"}},
        {'\u062E', new[]{"\uFEA5","\uFEA7","\uFEA8","\uFEA6"}},
        {'\u062F', new[]{"\uFEA9","","","\uFEAA"}},
        {'\u0630', new[]{"\uFEAB","","","\uFEAC"}},
        {'\u0631', new[]{"\uFEAD","","","\uFEAE"}},
        {'\u0632', new[]{"\uFEAF","","","\uFEB0"}},
        {'\u0633', new[]{"\uFEB1","\uFEB3","\uFEB4","\uFEB2"}},
        {'\u0634', new[]{"\uFEB5","\uFEB7","\uFEB8","\uFEB6"}},
        {'\u0635', new[]{"\uFEB9","\uFEBB","\uFEBC","\uFEBA"}},
        {'\u0636', new[]{"\uFEBD","\uFEBF","\uFEC0","\uFEBE"}},
        {'\u0637', new[]{"\uFEC1","\uFEC3","\uFEC4","\uFEC2"}},
        {'\u0638', new[]{"\uFEC5","\uFEC7","\uFEC8","\uFEC6"}},
        {'\u0639', new[]{"\uFEC9","\uFECB","\uFECC","\uFECA"}},
        {'\u063A', new[]{"\uFECD","\uFECF","\uFED0","\uFECE"}},
        {'\u0640', new[]{"\u0640","\u0640","\u0640","\u0640"}},
        {'\u0641', new[]{"\uFED1","\uFED3","\uFED4","\uFED2"}},
        {'\u0642', new[]{"\uFED5","\uFED7","\uFED8","\uFED6"}},
        {'\u0643', new[]{"\uFED9","\uFEDB","\uFEDC","\uFEDA"}},
        {'\u0644', new[]{"\uFEDD","\uFEDF","\uFEE0","\uFEDE"}},
        {'\u0645', new[]{"\uFEE1","\uFEE3","\uFEE4","\uFEE2"}},
        {'\u0646', new[]{"\uFEE5","\uFEE7","\uFEE8","\uFEE6"}},
        {'\u0647', new[]{"\uFEE9","\uFEEB","\uFEEC","\uFEEA"}},
        {'\u0648', new[]{"\uFEED","","","\uFEEE"}},
        {'\u0649', new[]{"\uFEEF","","","\uFEF0"}},
        {'\u064A', new[]{"\uFEF1","\uFEF3","\uFEF4","\uFEF2"}}
    };

    public static bool HasArabic(string s)
    {
        foreach (char c in s) if (F.ContainsKey(c)) return true;
        return false;
    }

    public static string Shape(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        char[] src = input.ToCharArray();
        var sb = new StringBuilder();
        for (int i = 0; i < src.Length; i++)
        {
            char c = src[i];
            string[] forms;
            if (!F.TryGetValue(c, out forms)) { sb.Append(c); continue; }

            char prev = '\0', next = '\0';
            for (int j = i - 1; j >= 0; j--) { if (src[j] != ' ') { prev = src[j]; break; } }
            for (int j = i + 1; j < src.Length; j++) { if (src[j] != ' ') { next = src[j]; break; } }

            bool prevJoinsForward = false, nextJoinsBackward = false;
            string[] pf;
            if (prev != '\0' && F.TryGetValue(prev, out pf) && pf[1] != "") prevJoinsForward = true;
            string[] nf;
            if (next != '\0' && F.TryGetValue(next, out nf) && nf[3] != "") nextJoinsBackward = true;

            int idx;
            if (prevJoinsForward && nextJoinsBackward && forms[2] != "") idx = 2;
            else if (prevJoinsForward && forms[3] != "") idx = 3;
            else if (nextJoinsBackward && forms[1] != "") idx = 1;
            else idx = 0;

            sb.Append(forms[idx]);
        }

        char[] shaped = sb.ToString().ToCharArray();
        System.Array.Reverse(shaped);
        return new string(shaped);
    }
}
