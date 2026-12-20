using System;
using UnityEngine;

// Settings for weak phones. The target device is a Galaxy A12 (Mali-G52, 3 GB RAM, 8
// cores), so the low profile trims draw distance, street furniture and street life
// before anything else. The file is Resources/perf.json so it can be tuned without
// touching code.
[Serializable]
public class PerfProfile
{
    public string name = "low";
    public int targetFrameRate = 30;
    public float farClip = 420f;
    public float fogDensity = 0.0026f;
    public int kitRadius = 190;
    public int maxProps = 140;
    public int pedestrians = 14;
    public int traffic = 8;
    public int pixelLightCount = 1;
    public float lodBias = 0.6f;

    public static PerfProfile Current = new PerfProfile();

    [Serializable]
    class File { public PerfProfile[] profiles; }

    public static PerfProfile Load()
    {
        var ta = Resources.Load<TextAsset>("perf");
        if (ta == null) { Debug.LogWarning("PERF perf.json missing, using the low profile"); Current = new PerfProfile(); return Current; }
        File f = null;
        try { f = JsonUtility.FromJson<File>(ta.text); }
        catch (Exception e) { Debug.LogWarning("PERF perf.json unreadable: " + e.Message); }
        if (f == null || f.profiles == null || f.profiles.Length == 0)
        {
            Current = new PerfProfile();
            return Current;
        }
        // pick by what the device reports, not by what we hope it is
        string want = "low";
        int cores = SystemInfo.processorCount;
        int memMB = SystemInfo.systemMemorySize;
        if (cores >= 8 && memMB >= 6000) want = "high";
        else if (cores >= 8 && memMB >= 3500) want = "medium";
        PerfProfile pick = null;
        for (int i = 0; i < f.profiles.Length; i++)
            if (f.profiles[i].name == want) pick = f.profiles[i];
        if (pick == null) pick = f.profiles[0];
        Current = pick;
        Debug.Log("PERF profile=" + pick.name + " cores=" + cores + " memMB=" + memMB
                  + " target=" + pick.targetFrameRate + " far=" + pick.farClip
                  + " props=" + pick.maxProps + " peds=" + pick.pedestrians + " traffic=" + pick.traffic);
        return pick;
    }
}
