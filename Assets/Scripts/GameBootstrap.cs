using UnityEngine;
using UnityEngine.Rendering;

public class GameBootstrap : MonoBehaviour
{
    public MaterialSet materials;

    void Awake()
    {
#if UNITY_ANDROID
        // low-end phone: a steady 30 is better than a ragged 45
        Application.targetFrameRate = 30;
        QualitySettings.vSyncCount = 0;
#else
        Application.targetFrameRate = 60;
#endif
        QualitySettings.SetQualityLevel(0, true);
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.shadowDistance = 0f;
        QualitySettings.antiAliasing = 0;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        QualitySettings.lodBias = 0.6f;

        MatLib.Set(materials);

        // weak-phone profile from Resources/perf.json: the A12 runs the low one
        var perf = PerfProfile.Load();
        Application.targetFrameRate = perf.targetFrameRate;
        QualitySettings.pixelLightCount = perf.pixelLightCount;
        QualitySettings.lodBias = perf.lodBias;

        var sky = MatLib.Skybox;
        if (sky != null)
        {
            sky.SetTexture("_MainTex", ProcTex.Sky(512, 256));
            RenderSettings.skybox = sky;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
#if UNITY_ANDROID
        RenderSettings.fogDensity = 0.0030f;   // fog hides the cut-off at the shorter draw distance
#else
        RenderSettings.fogDensity = 0.0009f;
#endif
        RenderSettings.fogColor = new Color(0.90f, 0.84f, 0.72f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.52f, 0.60f);
        RenderSettings.ambientEquatorColor = new Color(0.50f, 0.45f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.26f, 0.21f, 0.16f);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.87f, 0.70f);
        sun.intensity = 1.65f;
        sun.shadows = LightShadows.None;
        sun.shadowStrength = 0f;
        sunGo.transform.rotation = Quaternion.Euler(34f, 128f, 0f);

        DynamicGI.UpdateEnvironment();

        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 1f;
        RenderSettings.customReflectionTexture = null;

        var world = new GameObject("World").transform;
        world.SetParent(transform, false);

        // static city gets batched; traffic and the player car stay unbatched so they can move
        var cityRoot = new GameObject("City").transform;
        cityRoot.SetParent(world, false);
        // The world is real Khartoum now: the street network and the building footprints
        // come from OpenStreetMap, and the kit buildings stand on those footprints near
        // the player. CityBuilder's invented street is no longer built.
        try
        {
            OSMBuilder.Build(cityRoot, Vector3.zero);
        }
        catch (System.Exception e)
        {
            OSMBuilder.DiagError = e.GetType().Name + ": " + e.Message;
            Debug.LogException(e);
        }

        // one mesh per material for everything static: on a phone the draw calls
        // matter more than the vertices
        StaticMerge.Merge(cityRoot, "CityMerged");

        var moving = new GameObject("Moving").transform;
        moving.SetParent(world, false);

        // people on the pavements and traffic in the lanes, on the real OSM streets
        StreetLife.Build(moving, Vector3.zero, perf.pedestrians, perf.traffic, 20261220);
        // the old strip's traffic drives on a street the player cannot reach (the car is
        // held inside the OSM district), so it only cost renderers
        // VehicleFactory.SpawnTraffic(moving);

        // start on the street network itself, facing along the street, so the first
        // seconds of driving do not end in a wall
        // start at the middle of the OSM district: the extract is centred on the confluence,
        // so the busiest street node near the origin is a real Khartoum street
        Vector3 spawnPos = new Vector3(0f, 0.02f, 0f);
        Quaternion spawnRot = Quaternion.identity;
        Vector3 sp; Quaternion sr;
        if (OSMBuilder.SpawnOnRoad(spawnPos, out sp, out sr))
        {
            spawnPos = new Vector3(sp.x, sp.y + 0.02f, sp.z);
            spawnRot = sr;
        }
        // keep the opening frame inside the city, not on the river's edge: if the chosen
        // street is close to water, walk inland along the road until it is not
        for (int k = 0; k < 30; k++)
        {
            bool nearWater = false;
            for (int a = 0; a < 12 && !nearWater; a++)
            {
                Vector3 d = new Vector3(Mathf.Cos(a * Mathf.PI / 6f), 0f, Mathf.Sin(a * Mathf.PI / 6f));
                for (float dd = 20f; dd <= 90f; dd += 10f)
                    if (OSMBuilder.IsWaterWorld(spawnPos + d * dd)) { nearWater = true; break; }
            }
            if (!nearWater) break;
            Vector3 next; Quaternion nr;
            if (!OSMBuilder.SpawnOnRoad(spawnPos + spawnRot * Vector3.forward * 120f, out next, out nr)) break;
            spawnPos = new Vector3(next.x, next.y + 0.02f, next.z);
            spawnRot = nr;
        }
        // verification spawn: ?spot=nile puts the car on the bank facing Burj Al Fateh
        if (Application.absoluteURL != null && Application.absoluteURL.Contains("spot=nile"))
        {
            Vector3 tw = OSMBuilder.TowerWorld;
            Vector3 away = new Vector3(tw.x + 70f, 0f, tw.z + 70f);
            for (int k = 0; k < 40 && OSMBuilder.IsWaterWorld(away); k++) away += new Vector3(14f, 0f, 14f);
            spawnPos = new Vector3(away.x, 0.3f, away.z);
            Vector3 look = tw - spawnPos; look.y = 0f;
            spawnRot = Quaternion.LookRotation(look.normalized, Vector3.up);
            Debug.Log("SPAWN nile test at " + Mathf.RoundToInt(spawnPos.x) + "," + Mathf.RoundToInt(spawnPos.z)
                      + " tower " + Mathf.RoundToInt(tw.x) + "," + Mathf.RoundToInt(tw.z));
        }
        // ?spot=bank: stand on the far bank across the water and look back at the tower
        if (Application.absoluteURL != null && Application.absoluteURL.Contains("spot=bank"))
        {
            Vector3 tw = OSMBuilder.TowerWorld;
            Vector3 dir = Vector3.forward;
            float nearD = 0f;
            for (int a = 0; a < 24; a++)
            {
                Vector3 d2 = new Vector3(Mathf.Cos(a * Mathf.PI / 12f), 0f, Mathf.Sin(a * Mathf.PI / 12f));
                for (float d = 15f; d < 600f; d += 10f)
                    if (OSMBuilder.IsWaterWorld(tw + d2 * d))
                    {
                        if (nearD == 0f || d < nearD) { nearD = d; dir = d2; }
                        break;
                    }
            }
            float across = nearD + 30f;
            for (; across < 1200f; across += 10f)
                if (!OSMBuilder.IsWaterWorld(tw + dir * across)) break;
            Vector3 pos = tw + dir * (across + 14f);
            // the far bank is often 600-700 m off, which makes the tower a speck. Look
            // around the tower at 220-320 m for a spot on land that still has water in
            // sight, and stand there instead.
            if (across > 320f)
            {
                float bestScore = float.MaxValue;
                Vector3 bestPos = pos;
                for (int a2 = 0; a2 < 32; a2++)
                {
                    Vector3 d2 = new Vector3(Mathf.Cos(a2 * Mathf.PI / 16f), 0f, Mathf.Sin(a2 * Mathf.PI / 16f));
                    for (float r = 220f; r <= 320f; r += 25f)
                    {
                        Vector3 cand = tw + d2 * r;
                        if (OSMBuilder.IsWaterWorld(cand)) continue;
                        // an open line of sight to the tower: march the whole way and
                        // reject the spot if any building stands in the way
                        bool open = true;
                        Vector3 toT = tw - cand; toT.y = 0f;
                        float total = toT.magnitude;
                        Vector3 st = toT.normalized;
                        for (float m = 8f; m < total - 20f && open; m += 10f)
                            if (OSMBuilder.BuildingAt(cand + st * m + Vector3.up * 1.6f)) open = false;
                        if (!open) continue;
                        // and the river has to be in the shot: the line to the tower
                        // must cross water, so the camera stands on the far side of it
                        int waterHits = 0;
                        for (float m = 8f; m < total - 20f; m += 10f)
                            if (OSMBuilder.IsWaterWorld(cand + st * m)) waterHits++;
                        if (waterHits < 3) continue;
                        bool wn = false;
                        for (int a3 = 0; a3 < 16 && !wn; a3++)
                        {
                            Vector3 d3 = new Vector3(Mathf.Cos(a3 * Mathf.PI / 8f), 0f, Mathf.Sin(a3 * Mathf.PI / 8f));
                            for (float dd = 10f; dd < 120f; dd += 10f)
                                if (OSMBuilder.IsWaterWorld(cand + d3 * dd)) { wn = true; break; }
                        }
                        if (!wn) continue;
                        float score = Mathf.Abs(r - 250f);
                        if (score < bestScore) { bestScore = score; bestPos = cand; }
                    }
                }
                pos = bestPos;
                Debug.Log("SPAWN bank riverside at " + Mathf.RoundToInt(pos.x) + "," + Mathf.RoundToInt(pos.z)
                          + " dist " + Mathf.RoundToInt((pos - tw).magnitude));
            }
            spawnPos = new Vector3(pos.x, 0.3f, pos.z);
            Vector3 look = tw - spawnPos; look.y = 0f;
            spawnRot = Quaternion.LookRotation(look.normalized, Vector3.up);
            Debug.Log("SPAWN bank at " + Mathf.RoundToInt(spawnPos.x) + "," + Mathf.RoundToInt(spawnPos.z)
                      + " water at " + Mathf.RoundToInt(nearD) + " across " + Mathf.RoundToInt(across)
                      + " tower " + Mathf.RoundToInt(tw.x) + "," + Mathf.RoundToInt(tw.z));
        }
        // ?spot=corniche: stand on the riverside road and look along it, with the Nile
        // on one side and the tower ahead
        if (Application.absoluteURL != null && Application.absoluteURL.Contains("spot=corniche"))
        {
            Vector3 tw = OSMBuilder.TowerWorld;
            Vector3 best = tw; float bestScore = float.MaxValue;
            for (int a = 0; a < 48; a++)
            {
                Vector3 d = new Vector3(Mathf.Cos(a * Mathf.PI / 24f), 0f, Mathf.Sin(a * Mathf.PI / 24f));
                for (float r = 200f; r <= 320f; r += 10f)
                {
                    Vector3 cand = tw + d * r;
                    if (OSMBuilder.IsWaterWorld(cand)) continue;
                    bool shore = OSMBuilder.IsWaterWorld(cand + Vector3.right * 16f) || OSMBuilder.IsWaterWorld(cand - Vector3.right * 16f)
                              || OSMBuilder.IsWaterWorld(cand + Vector3.forward * 16f) || OSMBuilder.IsWaterWorld(cand - Vector3.forward * 16f);
                    if (!shore) continue;
                    float sc = Mathf.Abs(r - 250f);
                    if (sc < bestScore) { bestScore = sc; best = cand; }
                }
            }
            Vector3 toT = tw - best; toT.y = 0f;
            // face along the bank, not at the tower, so the road runs away down the frame
            Vector3 along = Vector3.Cross(Vector3.up, toT.normalized);
            // aim between the road and the tower: mostly at the landmark, with the
            // corniche running away across the frame
            Vector3 aim = (toT.normalized * 1.0f + along * 0.6f).normalized;
            if (Vector3.Dot(aim, along) < 0f) aim = (toT.normalized - along * 0.6f).normalized;
            spawnPos = new Vector3(best.x, 0.3f, best.z);
            spawnRot = Quaternion.LookRotation(aim, Vector3.up);
            Debug.Log("SPAWN corniche at " + Mathf.RoundToInt(best.x) + "," + Mathf.RoundToInt(best.z)
                      + " dist " + Mathf.RoundToInt((best - tw).magnitude));
        }
        OSMBuilder.DebugAt(spawnPos);
        OSMBuilder.Diag = "roads " + OSMBuilder.DiagRoads + " bld " + OSMBuilder.DiagBuildings +
                          " kit " + OSMBuilder.DiagKitPlaced + "/" + OSMBuilder.DiagKitMerged +
                          " spawn " + Mathf.RoundToInt(spawnPos.x) + "," + Mathf.RoundToInt(spawnPos.z) +
                          (string.IsNullOrEmpty(OSMBuilder.DiagError) ? "" : " ERR " + OSMBuilder.DiagError);
        var car = VehicleFactory.CreatePlayer(moving, spawnPos, spawnRot.eulerAngles.y);

        var camGo = new GameObject("MainCamera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.fieldOfView = 62f;
#if UNITY_ANDROID
        cam.farClipPlane = perf.farClip;
        cam.allowHDR = false;
        cam.allowMSAA = false;
#else
        cam.farClipPlane = Mathf.Max(perf.farClip, 900f);
#endif
        cam.nearClipPlane = 0.3f;
        camGo.transform.position = car.transform.position + new Vector3(0f, 3.2f, -7.9f);

        var follow = camGo.AddComponent<FollowCamera>();
        follow.target = car.transform;
        follow.car = car;

        LowResRenderer.Attach(cam);

        gameObject.AddComponent<Diagnostics>();

        var mr = gameObject.AddComponent<MissionRunner>();
        mr.Init(world, car);

        // navigation: the road graph, the map, the minimap, the route line and the
        // target marker, all built from code against the same OSM streets
        NavSetup.Build(world, car, mr);

        var hud = gameObject.AddComponent<Hud>();
        hud.Init(car);
    }
}
