using UnityEngine;

public class CarController : MonoBehaviour
{
    public static CarController Player;

    public Transform body;
    public Transform[] steerPivots;
    public Transform[] spinners;

    public float maxSpeed = 20f;
    public float accel = 5.5f;
    public float brakeDecel = 14f;
    public float coast = 4.5f;
    public float steerRate = 95f;
    public float maxWheelAngle = 30f;

    public float speed;
    public float heading;
    public bool hitSomething;

    public const float ZoneHeightFraction = 0.24f;

    float steerSmoothed;
    float prevSpeed;
    float blockedTimer;
    bool anchorSet;
    Vector3 anchorPos;
    float anchorTime;
    float unstickCooldown;
    Vector3 goodPos;
    float goodHeading;
    bool goodSet;
    float goodTimer;
    Vector3 lastRoadPos;
    bool lastRoadSet;

    void Awake()
    {
        Player = this;
    }

    // test-only driving inputs, set by TestAutopilot
    public static bool Autopilot;
    public static float AutoSteer;
    public static float AutoGas;

    void Update()
    {
        float dt = Time.deltaTime;

        bool left = false, right = false, gas = false, brake = false;
        PollScreen(ref left, ref right, ref gas, ref brake);

        // a test autopilot drives the car along the route so a headless run can reach a
        // junction and photograph the turn arrow. Off unless a test turns it on.
        if (Autopilot)
        {
            if (AutoSteer > 0.15f) right = true;
            else if (AutoSteer < -0.15f) left = true;
            gas = AutoGas > 0.1f;
            brake = AutoGas < -0.1f;
        }

        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) left = true;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) right = true;
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) gas = true;
        if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) brake = true;

        float steer = (right ? 1f : 0f) - (left ? 1f : 0f);
        float thr = (gas ? 1f : 0f) - (brake ? 1f : 0f);

        // a thumb press ramps in over a moment, and centres itself when released
        steerSmoothed = Mathf.MoveTowards(steerSmoothed, steer, dt * (steer == 0f ? 5.5f : 4f));

        prevSpeed = speed;

        if (thr > 0.01f)
        {
            // acceleration tapers off towards top speed instead of pulling flat
            float pull = 1f - 0.72f * Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed);
            speed += accel * pull * thr * dt;
        }
        else if (thr < -0.01f) speed += brakeDecel * thr * dt;
        else speed = Mathf.MoveTowards(speed, 0f, coast * dt);
        speed = Mathf.Clamp(speed, -7f, maxSpeed);

        // steering gets progressively less twitchy with speed: 95 deg/s at a crawl,
        // about 27 deg/s at 87 km/h, so a held button carves a lane instead of spinning
        float grip = Mathf.Clamp01(Mathf.Abs(speed) / 2.5f);
        // against a wall the car can still turn on the spot, otherwise a nose-in
        // between two buildings has no way out: no speed means no steering
        if (hitSomething) blockedTimer = 0.45f;
        else blockedTimer -= dt;
        if (blockedTimer > 0f) grip = Mathf.Max(grip, 0.55f);
        float speedDamp = 1f / (1f + Mathf.Abs(speed) * 0.11f);
        float dirSign = speed >= 0f ? 1f : -1f;
        transform.Rotate(0f, steerSmoothed * steerRate * grip * speedDamp * dirSign * dt, 0f);
        heading = transform.eulerAngles.y;

        transform.position += transform.forward * speed * dt;

        // no physics in the build: a soft wall around the whole district, so the
        // car cannot drive off the edge of the OSM ground into nothing
        Vector3 p = transform.position;
        Vector3 cp = OSMBuilder.ClampToDistrict(p);
        if (cp.x != p.x || cp.z != p.z)
        {
            transform.position = cp;
            speed *= 0.5f;
        }

        // and stop it going through the traffic
        hitSomething = CollisionWorld.Resolve(transform, 0.95f, 2.2f, ref speed);
        if (OSMBuilder.ResolveCar(transform, 0.95f, 2.2f, ref speed)) hitSomething = true;

        // kerb: the pavement is a step the car cannot cross sideways. If it was on the
        // carriageway a moment ago and its centre is now off it, put it back where it was
        // and keep the turn so it can steer away. Open ground away from roads is not held.
        bool onRoad = OSMBuilder.OnCarriageway(transform.position);
        if (onRoad) { lastRoadPos = transform.position; lastRoadSet = true; }
        else if (lastRoadSet && (transform.position - lastRoadPos).sqrMagnitude < 9f)
        {
            transform.position = lastRoadPos;
            speed *= 0.85f;
            hitSomething = true;
        }

        // remember somewhere the car actually drove, at speed and clear of anything,
        // every half second. That is where a stuck car is put back: by definition it
        // is a spot the car drove out of, so it cannot land inside a wall.
        goodTimer += dt;
        if (goodTimer > 0.5f)
        {
            goodTimer = 0f;
            if (!hitSomething && Mathf.Abs(speed) > 2.8f)
            {
                goodPos = transform.position;
                goodHeading = transform.eulerAngles.y;
                goodSet = true;
            }
        }

        // last resort, independent of the collision maths: judge it on how far the
        // car has actually travelled, not on its speed, because a car pressed into a
        // wall keeps re-accelerating and re-colliding every frame while going nowhere.
        // If it stays inside a three metre circle for three seconds with the
        // accelerator held, put it back on the nearest street facing along it.
        if (thr > 0.01f)
        {
            if (!anchorSet) { anchorSet = true; anchorPos = transform.position; anchorTime = Time.time; }
            Vector3 moved = transform.position - anchorPos;
            moved.y = 0f;
            if (moved.magnitude > 3f)
            {
                anchorPos = transform.position;
                anchorTime = Time.time;
            }
            else if (Time.time - anchorTime > 3f && Time.time > unstickCooldown)
            {
                anchorSet = false;
                bool placed = false;
                if (goodSet)
                {
                    transform.position = new Vector3(goodPos.x, goodPos.y + 0.02f, goodPos.z);
                    transform.rotation = Quaternion.Euler(0f, goodHeading, 0f);
                    speed = 0f;
                    placed = true;
                }
                else
                {
                    Vector3 roadPos, roadDir;
                    if (OSMBuilder.ClearRoadPoint(transform.position, out roadPos, out roadDir))
                    {
                        transform.position = new Vector3(roadPos.x, roadPos.y + 0.02f, roadPos.z);
                        transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);
                        speed = 0f;
                        placed = true;
                    }
                }
                if (placed)
                {
                    unstickCooldown = Time.time + 5f;
                    if (Hud.Inst != null)
                        Hud.Inst.ShowLine(ArabicText.Shape("\u062A\u0645 \u0625\u0631\u062C\u0627\u0639\u0643 \u0625\u0644\u0649 \u0627\u0644\u0637\u0631\u064A\u0642"));
                }
            }
        }
        else anchorSet = false;

        if (body != null)
        {
            float lateral = -steerSmoothed * 4.2f * grip;
            float accelNow = (speed - prevSpeed) / Mathf.Max(dt, 0.0001f);
            float pitch = Mathf.Clamp(-accelNow * 0.10f, -3.2f, 3.2f);
            var want = Quaternion.Euler(pitch, 0f, lateral);
            body.localRotation = Quaternion.Slerp(body.localRotation, want, 1f - Mathf.Exp(-7f * dt));
        }
        if (steerPivots != null)
        {
            var w = Quaternion.Euler(0f, steerSmoothed * maxWheelAngle, 0f);
            for (int i = 0; i < steerPivots.Length; i++)
                if (steerPivots[i] != null)
                    steerPivots[i].localRotation = Quaternion.Slerp(steerPivots[i].localRotation, w, 1f - Mathf.Exp(-12f * dt));
        }
        if (spinners != null)
        {
            float spin = speed * 55f * dt;
            for (int i = 0; i < spinners.Length; i++)
                if (spinners[i] != null) spinners[i].Rotate(spin, 0f, 0f, Space.Self);
        }
    }

    void PollScreen(ref bool left, ref bool right, ref bool gas, ref bool brake)
    {
        if (Hud.CreditsOpen) return;   // the credits panel is open; do not drive
        float w = Screen.width;
        float h = Screen.height;
        float zoneTop = h * ZoneHeightFraction;

        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.touches[i];
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
            Classify(t.position, w, zoneTop, ref left, ref right, ref gas, ref brake);
        }
        if (Input.GetMouseButton(0))
            Classify(Input.mousePosition, w, zoneTop, ref left, ref right, ref gas, ref brake);
    }

    static void Classify(Vector2 p, float w, float zoneTop, ref bool left, ref bool right, ref bool gas, ref bool brake)
    {
        if (p.y > zoneTop || p.y < 0f) return;
        float x = p.x / w;
        if (x < 0.25f) left = true;
        else if (x < 0.5f) right = true;
        else if (x < 0.75f) brake = true;
        else gas = true;
    }

    public float Kmh { get { return Mathf.Abs(speed) * 3.6f; } }
}
