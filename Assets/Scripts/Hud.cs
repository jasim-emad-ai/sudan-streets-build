using UnityEngine;

public class Hud : MonoBehaviour
{
    CarController car;
    Font font;
    float fps;
    public static Hud Inst;
    public static bool CreditsOpen;
    MissionRunner missions;
    string line = "";
    float lineUntil;
    bool showCredits;
    Texture2D white;
    bool startSet;
    Vector3 startPos;
    bool moved;

    public void Init(CarController c)
    {
        car = c;
        font = FontLibrary.Arabic;
        Inst = this;
        missions = MissionRunner.Inst;
        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt > 0.0001f)
        {
            float inst = 1f / dt;
            fps = fps <= 0.1f ? inst : Mathf.Lerp(fps, inst, 0.08f);
        }
    }

    void OnGUI()
    {
        if (car == null) return;

        var label = new GUIStyle(GUI.skin.label);
        label.fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height * 0.026f));
        label.normal.textColor = Color.white;
        if (font != null) label.font = font;

        // build diagnostics: what the OSM city actually loaded and where the car spawned
        var diag = new GUIStyle(GUI.skin.label);
        diag.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.019f));
        diag.normal.textColor = new Color(1f, 0.95f, 0.6f, 0.95f);
        GUI.Label(new Rect(16f, Screen.height - diag.fontSize - 10f, Screen.width - 32f, diag.fontSize + 6f), OSMBuilder.Diag, diag);

        float y = 14f;
        GUI.Label(new Rect(24f, y, 460f, 40f), ((int)car.Kmh).ToString() + " km/h", label);
        y += label.fontSize + 6f;
        // Arabic is shaped once here; the number stays outside so it is not reversed
        GUI.Label(new Rect(24f, y, 460f, 30f),
            Mathf.RoundToInt(car.heading).ToString() + "\u00B0 " + ArabicText.Shape("\u0627\u062A\u062C\u0627\u0647"), label);
        y += label.fontSize + 2f;
        // frame time in ms as well as fps: on the phone the milliseconds are what matter
        GUI.Label(new Rect(24f, y, 460f, 30f), "FPS " + Mathf.RoundToInt(fps) + " / " + Mathf.RoundToInt(1000f / Mathf.Max(1f, fps)) + " ms", label);

        if (missions == null) missions = MissionRunner.Inst;
        if (missions != null) DrawMissions(label);

        // touch zones, drawn exactly where the car polls for presses
        float zoneH = Screen.height * CarController.ZoneHeightFraction;
        float top = Screen.height - zoneH;
        string[] names =
        {
            ArabicText.Shape("\u0634\u0645\u0627\u0644"),
            ArabicText.Shape("\u064A\u0645\u064A\u0646"),
            ArabicText.Shape("\u0641\u0631\u0627\u0645\u0644"),
            ArabicText.Shape("\u0628\u0646\u0632\u064A\u0646")
        };

        var btn = new GUIStyle(GUI.skin.button);
        btn.fontSize = Mathf.RoundToInt(Mathf.Min(zoneH * 0.3f, Screen.width * 0.055f));
        btn.alignment = TextAnchor.MiddleCenter;
        if (font != null) btn.font = font;

        for (int i = 0; i < 4; i++)
        {
            var r = new Rect(Screen.width * 0.25f * i + 6f, top + zoneH * 0.2f, Screen.width * 0.25f - 12f, zoneH * 0.62f);
            GUI.Box(r, names[i], btn);
        }

        // credits, reachable from the game itself: the licences require the credit
        // to be visible to the player, not only present in the repository
        var creditBtn = new GUIStyle(GUI.skin.button);
        creditBtn.fontSize = Mathf.RoundToInt(Screen.height * 0.022f);
        if (GUI.Button(new Rect(24f, Screen.height * 0.135f, Screen.height * 0.052f, Screen.height * 0.042f), "©", creditBtn))
        {
            showCredits = !showCredits;
            CreditsOpen = showCredits;
        }
        if (showCredits) DrawCredits(label);
    }

    void DrawCredits(GUIStyle basis)
    {
        if (white != null)
        {
            GUI.color = new Color(0.04f, 0.04f, 0.05f, 0.94f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
            GUI.color = Color.white;
        }

        var head = new GUIStyle(basis);
        head.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
        head.alignment = TextAnchor.MiddleRight;
        head.wordWrap = true;

        var body = new GUIStyle(basis);
        body.fontSize = Mathf.RoundToInt(Screen.height * 0.019f);
        body.alignment = TextAnchor.UpperRight;
        body.wordWrap = true;

        float y = Screen.height * 0.06f;
        GUI.Label(new Rect(16f, y, Screen.width - 32f, 40f), ArabicText.Shape("\u0627\u0644\u0645\u0635\u0627\u062F\u0631 \u0648\u0627\u0644\u062A\u0631\u0627\u062E\u064A\u0635"), head);
        y += Screen.height * 0.055f;

        string[] lines =
        {
            ArabicText.Shape("\u0627\u0644\u0633\u064A\u0627\u0631\u0629"),
            "Muscle Car 3D Model - brightretro",
            "OpenGameArt.org - CC BY 3.0",
            "creativecommons.org/licenses/by/3.0/",
            ArabicText.Shape("\u0627\u0644\u062A\u0639\u062F\u064A\u0644\u0627\u062A: \u062A\u062D\u0648\u064A\u0644 \u0627\u0644\u0645\u0648\u0627\u062F\u060C \u0639\u062C\u0644\u0627\u062A \u0645\u0646 \u0627\u0644\u0635\u0641\u0631\u060C \u062A\u063A\u064A\u064A\u0631 \u0627\u0644\u0644\u0648\u0646 \u0648\u0627\u0644\u0625\u0636\u0627\u0621\u0629"),
            "",
            "\u00A9 OpenStreetMap contributors",
            "openstreetmap.org/copyright - ODbL 1.0",
            ArabicText.Shape("\u0628\u064A\u0627\u0646\u0627\u062A \u0627\u0644\u0634\u0648\u0627\u0631\u0639 \u0648\u0627\u0644\u0645\u0628\u0627\u0646\u064A \u0645\u0636\u0645\u0651\u0646\u0629 \u062F\u0627\u062E\u0644 \u0627\u0644\u0644\u0639\u0628\u0629"),
            "",
            "Kenney Car Kit - CC0 (openGameArt.org)",
            "",
            ArabicText.Shape("\u0628\u0627\u0642\u064A \u0627\u0644\u0644\u0639\u0628\u0629 \u0645\u0646 \u0625\u0646\u062A\u0627\u062C \u0635\u0627\u062D\u0628 \u0627\u0644\u0644\u0639\u0628\u0629")
        };
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) { y += body.fontSize * 0.6f; continue; }
            GUI.Label(new Rect(16f, y, Screen.width - 32f, body.fontSize * 1.6f), lines[i], body);
            y += body.fontSize * 1.35f;
        }

        var back = new GUIStyle(GUI.skin.button);
        back.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
        back.alignment = TextAnchor.MiddleCenter;
        if (font != null) back.font = font;
        if (GUI.Button(new Rect(Screen.width * 0.22f, Screen.height * 0.86f, Screen.width * 0.56f, Screen.height * 0.06f), ArabicText.Shape("\u0631\u062C\u0648\u0639"), back))
        {
            showCredits = false;
            CreditsOpen = false;
        }
    }

    public void ShowLine(string s)
    {
        line = s;
        lineUntil = Time.time + 3.5f;
    }

    void DrawMissions(GUIStyle basis)
    {
        var small = new GUIStyle(basis);
        small.fontSize = Mathf.Max(11, Mathf.RoundToInt(Screen.height * 0.019f));
        small.alignment = TextAnchor.MiddleRight;

        float lineH = small.fontSize + 8f;
        float w = Screen.width * 0.58f;
        float rx = Screen.width - 12f - w;
        float ry = 14f;

        GUI.Label(new Rect(rx, ry, w, lineH),
            ArabicText.Shape("\u0627\u0644\u0645\u062C\u0645\u0648\u0639") + " " + missions.earnings.ToString(), small);
        ry += lineH + 2f;

        string mUnit = ArabicText.Shape("\u0645");
        string sUnit = ArabicText.Shape("\u062B");


        // first seconds: tell the player what to do, gone as soon as the car moves
        if (!startSet) { startSet = true; startPos = car.transform.position; }
        if (!moved && (car.transform.position - startPos).magnitude > 8f) moved = true;
        if (!moved)
        {
            var ban = new GUIStyle(basis);
            ban.fontSize = Mathf.RoundToInt(Screen.height * 0.034f);
            ban.alignment = TextAnchor.MiddleCenter;
            // the hint sits on a plate the size of its own text: a full width bar at
            // 0.55 black read as a dark band lying across the river
            string hint = ArabicText.Shape("\u0627\u062A\u0628\u0639 \u0627\u0644\u0633\u0647\u0645 \u0625\u0644\u0649 \u0627\u0644\u0647\u062F\u0641");
            if (white != null)
            {
                float tw = Mathf.Max(Screen.width * 0.16f, ban.CalcSize(new GUIContent(hint)).x + Screen.height * 0.05f);
                tw = Mathf.Min(tw, Screen.width * 0.72f);
                GUI.color = new Color(0f, 0f, 0f, 0.30f);
                GUI.DrawTexture(new Rect((Screen.width - tw) * 0.5f, Screen.height * 0.50f, tw, 56f), white);
                GUI.color = Color.white;
            }
            GUI.Label(new Rect(0f, Screen.height * 0.50f, Screen.width, 56f), hint, ban);
        }

        if (Time.time < lineUntil)
        {
            var note = new GUIStyle(basis);
            note.fontSize = Mathf.RoundToInt(Screen.height * 0.028f);
            note.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0f, Screen.height * 0.43f, Screen.width, 40f), line, note);
        }

        if (missions.FlashActive)
        {
            var big = new GUIStyle(basis);
            big.fontSize = Mathf.RoundToInt(Screen.height * 0.033f);
            big.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0f, Screen.height * 0.38f, Screen.width, 46f), missions.flash, big);
        }
    }
}
