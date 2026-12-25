using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class VirtualLabBootstrap : MonoBehaviour
{
    private readonly List<string> vessel = new List<string>();
    private readonly Dictionary<string, float> vesselAmounts = new Dictionary<string, float>();
    private readonly Dictionary<string, Substance> substances = new Dictionary<string, Substance>();
    private readonly List<Renderer> liquidRenderers = new List<Renderer>();
    private readonly List<Renderer> beakerLayers = new List<Renderer>();
    private readonly List<Color> layerColors = new List<Color>();
    private readonly List<float> layerAmounts = new List<float>();
    private Material liquidMaterial;
    private Renderer beakerLiquidRenderer;
    private Renderer tubeLiquidRenderer;
    private Renderer flaskLiquidRenderer;
    private Renderer precipitateRenderer;
    private TextMesh selectedText;
    private TextMesh logText;
    private TextMesh temperatureText;
    private Transform shakerTray;
    private Vector3 trayHome;
    private GameObject muteSlash;
    private Material iconInk;
    private TextMesh scaleDisplay;
    private float measuredGrams;
    private Renderer scaleScreen, bigScreen;   // LCD na vagata i golemiot ekran na zidot
    private TextMesh bigReading, bigGoal;
    private const float GramTolerance = .15f;  // zeleno: tocno
    private const float GramNear = .6f;        // zolto: blisku
    private ParticleSystem smoke;      // gas inside the beaker
    private ParticleSystem bubbles;    // bubbles inside the beaker
    private ParticleSystem heatSmoke;  // vapour in the flask neck
    private GameObject flame;
    private AudioSource audioSource;
    private AudioSource reactionAudioSource;
    private Camera mainCamera;
    private VrGazeController vrController;
    private string selectedKey;
    private string tubeSampleKey;
    private bool tubeHasSample;
    private float temperature = 22f;
    private Color currentLiquidColor = new Color(.25f, .68f, .93f, .72f);
    private bool burnerOn;
    private Material powerFace;
    private LlmReactionService llm;
    private bool reacting;
    private bool animating;
    private bool sampleMeasured;
    private bool inFlask;
    private Transform tubeRig, flaskRig, beakerRig;
    private readonly Vector3 tubeHome = new Vector3(.45f, 1.32f, -.18f);
    private static readonly Vector3 burnerHome = new Vector3(1.86f, 1.02f, -.25f);
    private static readonly Vector3 flaskHome = burnerHome + Vector3.up * 1.17f;
    private readonly Vector3 beakerHome = new Vector3(-.9f, 1.55f, -.2f);
    private readonly Dictionary<string, Transform> jars = new Dictionary<string, Transform>();
    private readonly Dictionary<string, Vector3> jarHomes = new Dictionary<string, Vector3>();
    private Renderer pourStream;
    private Mesh particleMesh;

    // Short chemistry hints sent to the LLM (the jar names alone are ambiguous)
    private readonly Dictionary<string, string> chem = new Dictionary<string, string>
    {
        {"acid", "Kiselina (acid, HCl)"},
        {"base", "Baza (base, NaOH)"},
        {"copper", "Bakar sulfat (CuSO4)"},
        {"carbonate", "Karbonat (Na2CO3)"}
    };

    private struct Substance
    {
        public string Name;
        public Color Color;
        public float Grams;

        public Substance(string name, Color color, float grams)
        {
            Name = name;
            Color = color;
            Grams = grams;
        }
    }

    private readonly Dictionary<string, (GameObject dot, TextMesh reading)> history = new();
    private TextMesh hint;
    private Transform held, destination;
    private Vector3 pickup;
    private object owner;
    private Vector3 grabPoint;
    private bool jarMoved;
    private GameObject dropMarker;

    private void BuildHistory(Transform screen)
    {
        foreach (var pair in substances)
        {
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(screen, false);
            dot.transform.localScale = new Vector3(.105f, .085f, .085f);
            dot.GetComponent<Renderer>().material = NewMaterial(pair.Value.Color);
            var reading = ConsoleText(screen, "", Vector3.zero, .035f,.34f,.115f);
            reading.color = scaleDisplay.color;
            history[pair.Key] = (dot, reading);
        }
    }

    private void RefreshGuide()
    {
        int slot = 0;
        foreach (var row in history)
        {
            vesselAmounts.TryGetValue(row.Key, out float grams);
            if (tubeSampleKey == row.Key) grams += measuredGrams;
            var (dot, reading) = row.Value;
            dot.SetActive(grams > 0f);
            reading.gameObject.SetActive(grams > 0f);
            if (grams <= 0f) continue;
            float x = -.37f + .46f * (slot % 2);
            float y = .076f - .152f * (slot / 2);
            dot.transform.localPosition = new Vector3(x, y, -.065f);
            reading.transform.localPosition = new Vector3(x + .235f, y, -.065f);
            reading.text = grams.ToString("0.0") + " g";
            slot++;
        }
        if (inFlask || vesselAmounts.Count > 1)
        {
            hint.text = "";
            return;
        }
        if (tubeHasSample && sampleMeasured && tubeSampleKey != null)
        {
            float goalGrams = substances[tubeSampleKey].Grams;
            float off = measuredGrams - goalGrams;
            string have = "Cel: " + goalGrams.ToString("0.0") + " g | Imas: " + measuredGrams.ToString("0.0") + " g";
            hint.text = Mathf.Abs(off) <= GramTolerance
                ? have + " - tocno! Povleci vo casa."
                : have + " (" + (off > 0 ? "-" : "+") + Mathf.Abs(off).ToString("0.0") + " g)";
            return;
        }
        string first = vessel.Count > 0 ? vessel[0] : tubeSampleKey;
        if (first == null)
        {
            hint.text = "Sovet: Povleci supstancija do epruvetata.";
            return;
        }
        string next = first == "acid" || first == "copper" ? "base" : "acid";
        string goal = first == "copper" ? "sin talog" : first == "carbonate" ? "meurcinja" : "neutralizacija";
        float remaining = substances[next].Grams - (tubeSampleKey == next ? measuredGrams : 0f);
        string amount = Mathf.Abs(remaining) < .05f ? "Dodaj vo casa" :
            (remaining > 0 ? "+" : "-") + Mathf.Abs(remaining).ToString("0.0") + " g";
        hint.text = "Vezba: " + goal + " | " + substances[next].Name + " " + amount;
    }

    // Aim at a destination with either controller or the desktop mouse.
    // Only the owning pointer may commit the drop.
    public void Drag(object pointer, Ray ray, bool down, bool pressed, bool tracked)
    {
        if (held == null)
        {
            if (!tracked || !down || animating || reacting || inFlask) return;
            if (!Physics.Raycast(ray, out var hit, 20f)) return;
            var jar = hit.collider.GetComponentInParent<ClickableSubstance>();
            if (jar != null && !tubeHasSample)
            {
                held = jar.transform;
                destination = tubeRig;
                grabPoint = ray.GetPoint(Vector3.Distance(ray.origin, held.position));
                jarMoved = false;
            }
            else if (hit.transform.IsChildOf(tubeRig) && tubeHasSample)
            {
                held = tubeRig;
                destination = sampleMeasured ? beakerRig : trayTarget;
            }
            else if (hit.transform.IsChildOf(beakerRig) && vessel.Count > 0 && !tubeHasSample)
            {
                held = beakerRig;
                destination = flaskRig;
            }
            else return;
            owner = pointer;
            pickup = held.position;
            animating = true;
            dropMarker.SetActive(destination != tubeRig);
        }
        if (owner != pointer) return;
        bool pouringJar = destination == tubeRig;
        if (pouringJar && tracked && !jarMoved)
        {
            // A stationary click or trigger tap still selects the jar.
            jarMoved = Vector3.Distance(ray.GetPoint(Vector3.Distance(ray.origin, pickup)), grabPoint) > .17f;
            if (!jarMoved && pressed) return;
            if (jarMoved) dropMarker.SetActive(true);
        }
        Vector3 target = destination.position;
        if (destination == flaskRig) target.y += .32f;
        float depth = Vector3.Dot(target - ray.origin, ray.direction);
        Vector3 aim = ray.GetPoint(Mathf.Max(0, depth));
        dropMarker.transform.position = destination.position + Vector3.up *
            (destination == trayTarget ? .04f : destination == flaskRig ? .93f : pouringJar ? .6f : .74f);
        bool valid = tracked && depth > 0 && ((aim - target).magnitude < .58f ||
            Vector3.Cross(dropMarker.transform.position - ray.origin, ray.direction).magnitude < .38f);
        dropMarker.GetComponent<Renderer>().material.color = valid ? Color.green : Color.cyan;
        if (pressed && tracked)
        {
            float distance = pouringJar ? Vector3.Distance(ray.origin, target) : Vector3.Distance(ray.origin, pickup);
            Vector3 point = ray.GetPoint(distance);
            point.y = Mathf.Clamp(point.y, 1.65f, 4f);
            point.z = Mathf.Clamp(point.z, -.85f, .65f);
            point.x = Mathf.Clamp(point.x, -4f, 4f);
            held.position = point;
            return;
        }
        string jarKey = pouringJar ? held.GetComponent<ClickableSubstance>().Key : null;
        if (!valid) held.position = pickup;
        held = null;
        owner = null;
        dropMarker.SetActive(false);
        animating = false;
        if (pouringJar)
        {
            if (tracked && (!jarMoved || valid)) SelectSubstance(jarKey);
            return;
        }
        if (!valid) return;
        if (destination == trayTarget) MeasureSelected();
        else if (destination == beakerRig) PourSelected();
        else StartCoroutine(TransferToFlask());
    }

    private Transform trayTarget;

    // Revolve a cross section around Y. The inner wall returns down the
    // inside of the rim, leaving a real opening when viewed from above.
    private static Mesh Revolve(params Vector2[] profile)
    {
        const int sides = 40;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        foreach (Vector2 p in profile)
        {
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                vertices.Add(new Vector3(p.x * Mathf.Cos(angle), p.y, p.x * Mathf.Sin(angle)));
                if (start == 0) continue;
                int a = start + i, b = start + (i + 1) % sides;
                indices.AddRange(new [] {a-sides,a,b,b,b-sides,a-sides});
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    private void ShapeGlass(GameObject glass, float radius, float bottom, float top)
    {
        glass.transform.localScale = Vector3.one;
        glass.GetComponent<MeshFilter>().mesh = Revolve(new(0,bottom),new(radius,bottom),
            new(radius,top-.035f),new(radius+.014f,top-.025f),new(radius+.014f,top),
            new(radius-.012f,top),new(radius-.012f,bottom+.025f),new(0,bottom+.025f));
        var collider = glass.GetComponent<CapsuleCollider>();
        collider.radius = radius;
        collider.height = top-bottom;
        collider.center = Vector3.up * ((top+bottom)/2);
    }

    private void Start()
    {
        substances["acid"] = new Substance("Kiselina", new Color(1f, .84f, .25f), 8.5f);
        substances["base"] = new Substance("Baza", new Color(.34f, .78f, .50f), 7.2f);
        substances["copper"] = new Substance("Bakar sulfat", new Color(.12f, .45f, 1f), 5.4f);
        substances["carbonate"] = new Substance("Karbonat", Color.white, 6.1f);

        audioSource = gameObject.AddComponent<AudioSource>();
        reactionAudioSource = gameObject.AddComponent<AudioSource>();
        reactionAudioSource.playOnAwake = false;
        reactionAudioSource.loop = false;
        reactionAudioSource.volume = .3f;
        llm = gameObject.AddComponent<LlmReactionService>();
        llm.ApiKey = LoadApiKey();
        BuildScene();
        BuildPanel();
        SetupVrMode();
        Log("Laboratorijata e podgotvena. Izberi supstancija za pocetok.");
    }

    private void Update()
    {
        if (!vrController.IsVrEnabled)
            Drag(this, mainCamera.ScreenPointToRay(Input.mousePosition), Input.GetMouseButtonDown(0), Input.GetMouseButton(0), true);
        if (burnerOn)
        {
            temperature = Mathf.Min(95f, temperature + Time.deltaTime * 6f);
            if (!heatSummaryShown && temperature >= 95f) ShowHeatResult(true);
            UpdateTemperature();
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectSubstance("acid");
        if (Input.GetKeyDown(KeyCode.Alpha2)) SelectSubstance("base");
        if (Input.GetKeyDown(KeyCode.Alpha3)) SelectSubstance("copper");
        if (Input.GetKeyDown(KeyCode.Alpha4)) SelectSubstance("carbonate");
        if (Input.GetKeyDown(KeyCode.M)) MeasureSelected();
        if (Input.GetKeyDown(KeyCode.UpArrow)) AdjustMeasurement(.1f);
        if (Input.GetKeyDown(KeyCode.DownArrow)) AdjustMeasurement(-.1f);
        if (Input.GetKeyDown(KeyCode.P)) PourSelected();
        if (Input.GetKeyDown(KeyCode.X)) Mix();
        if (Input.GetKeyDown(KeyCode.F)) PourIntoFlask();
        if (Input.GetKeyDown(KeyCode.H)) ToggleHeat();
        if (Input.GetKeyDown(KeyCode.U)) ToggleSound();
        if (Input.GetKeyDown(KeyCode.R)) ResetExperiment();
        if (Input.GetKeyDown(KeyCode.V)) ToggleVrMode();

        // Quick-test keys: fill the beaker in one press, then press X to mix
        if (Input.GetKeyDown(KeyCode.F1)) QuickFill("copper", "carbonate"); // LLM
        if (Input.GetKeyDown(KeyCode.F2)) QuickFill("acid", "copper");      // LLM
        if (Input.GetKeyDown(KeyCode.F3)) QuickFill("base", "carbonate");   // LLM
        if (Input.GetKeyDown(KeyCode.F4)) QuickFill("acid", "base");        // static
    }

    private void BuildScene()
    {
        mainCamera = Camera.main;
        if (mainCamera == null)
        {
            mainCamera = new GameObject("Main Camera").AddComponent<Camera>();
            mainCamera.tag = "MainCamera";
        }
        mainCamera.transform.position = new Vector3(.65f, 4.4f, -8.8f);
        mainCamera.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
        mainCamera.backgroundColor = new Color(.70f, .85f, .95f);
        RenderSettings.ambientLight = new Color(.66f, .73f, .80f);
        if (mainCamera.GetComponent<AudioListener>() == null)
        {
            mainCamera.gameObject.AddComponent<AudioListener>();
        }

        var light = new GameObject("Key Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        // Keep the floor surface at ground level, below the bench, with edges outside the normal view.
        CreateCube("Floor", new Vector3(.5f, -.16f, -2f), new Vector3(30f, .12f, 30f), new Color(.53f, .61f, .66f));
        CreateCube("Back Wall", new Vector3(.5f, 3.5f, 2.8f), new Vector3(19.2f, 7.2f, .16f), new Color(.80f, .89f, .94f));
        CreateCube("Lab Bench", new Vector3(-.22f, .75f, -.2f), new Vector3(5.7f, .38f, 1.8f), new Color(.76f, .49f, .29f));
        CreateCube("Bench Front", new Vector3(-.22f, .2f, -1.15f), new Vector3(5.75f, 1f, .20f), new Color(.58f, .34f, .20f));
        // End the shelf before the reaction board, with a visible horizontal gap.
        CreateCube("Shelf", new Vector3(-1.6f, 2.95f, 2.15f), new Vector3(3.8f, .12f, .42f), new Color(.38f, .43f, .48f));
        BuildRoom();

        liquidMaterial = NewMaterial(new Color(.25f, .68f, .93f, .72f));

        Vector3 beakerPos = beakerHome;
        Vector3 flaskPos = flaskHome;

        CreateShaker();
        CreateBeaker(beakerPos);
        CreateTestTube(tubeHome);
        CreateFlask(flaskPos);
        CreateBurner(burnerHome);
        CreateScale(new Vector3(-2.24f, .94f + .14f, -.28f)); // bench top + half body height

        float jarY = 2.95f + .06f + .42f; // shelf top + cylinder half height
        CreateSubstanceJar("acid", new Vector3(-2.6f, jarY, 2.15f));
        CreateSubstanceJar("base", new Vector3(-1.75f, jarY, 2.15f));
        CreateSubstanceJar("copper", new Vector3(-.9f, jarY, 2.15f));
        CreateSubstanceJar("carbonate", new Vector3(-.05f, jarY, 2.15f));

        // Particles are placed in WORLD space (not parented to the scaled glass,
        // because the glass has non-uniform scale which would distort them).

        // Bubbles: start at the bottom of the liquid, rise ~0.4 and die at the surface
        bubbles = CreateParticle("Bubbles", beakerPos + new Vector3(0f, -.23f, 0f),
            new Color(.9f, .97f, 1f, .8f), .035f, .3f, .17f, 1.3f, 25f);

        // Gas/smoke: starts at the liquid surface, stays below the rim
        smoke = CreateParticle("Smoke", beakerPos + new Vector3(0f, .05f, 0f),
            new Color(.82f, .86f, .88f, .45f), .12f, .12f, .15f, 1.5f, 8f);

        // Flask vapour: inside the flask neck (neck radius ~0.09)
        heatSmoke = CreateParticle("HeatSmoke", flaskPos + new Vector3(0f, .6f, 0f),
            new Color(.82f, .86f, .88f, .45f), .06f, .15f, .06f, 1.2f, 8f);

        smoke.Stop();
        bubbles.Stop();
        heatSmoke.Stop();
        tubeRig = CreateRig("Tube Movement", tubeHome, GameObject.Find("Test Tube").transform, tubeLiquidRenderer.transform);
        flaskRig = CreateRig("Flask Movement", flaskHome, GameObject.Find("Flask").transform,
            GameObject.Find("Flask Neck").transform, flaskLiquidRenderer.transform, heatSmoke.transform);
        beakerRig = CreateRig("Beaker Movement", beakerHome, GameObject.Find("Beaker").transform,
            beakerLiquidRenderer.transform, precipitateRenderer.transform);
        pourStream = CreateSegment("Pour Stream", NewMaterial(Color.white));
        pourStream.enabled = false;
    }

    private void BuildPanel()
    {
        var title = AddPanelText("Virtuelna laboratorija", new Vector3(-3.4f, 4.8f, 2.60f), .105f, FontStyle.Bold);
        FitText(title, 3.7f, .48f);
        CreateCube("Title Underline", new Vector3(-1.55f, 4.25f, 2.62f), new Vector3(3.7f, .025f, .025f), new Color(.22f, .65f, .88f));

        // Tabla: pogolema (5.3 x 3.2) za cituvanje od daleku vo VR.
        const float bx = 3.25f, by = 4.10f, bw = 5.3f, bh = 3.2f, left = .93f, tw = 4.65f;
        float top = by + bh / 2f;
        CreateCube("Reaction Board Frame", new Vector3(bx, by, 2.65f), new Vector3(bw, bh, .12f), new Color(.57f, .48f, .45f));
        CreateCube("Reaction Board", new Vector3(bx, by, 2.56f), new Vector3(bw - .13f, bh - .13f, .05f), new Color(.97f, .96f, .94f));
        var heading = AddPanelText("Tek na reakcijata", new Vector3(bx, top - .12f, 2.51f), .095f, FontStyle.Bold);
        heading.anchor = TextAnchor.UpperCenter;
        FitText(heading, 4.6f, .40f);
        CreateCube("Board Divider", new Vector3(bx, top - .68f, 2.51f), new Vector3(tw, .02f, .015f), new Color(.25f, .67f, .9f));
        selectedText = AddPanelText("Izberi supstancija za pocetok.", new Vector3(left, top - .74f, 2.50f), .05f, FontStyle.Bold);
        FitText(selectedText, tw, .30f, true);
        logText = AddPanelText("", new Vector3(left, top - 1.12f, 2.50f), .07f, FontStyle.Bold);
        FitText(logText, tw, 1.35f, true);
        CreateCube("Advice Divider", new Vector3(bx, 3.12f, 2.51f), new Vector3(tw, .012f, .015f), new Color(.72f, .76f, .80f));

        CreateIcons();
        hint = AddPanelText("", new Vector3(left, 3.06f, 2.49f), .05f, FontStyle.Bold);
        FitText(hint, tw, .45f, true);
        RefreshGuide();
    }

    // Zatvorena laboratoriska soba okolu rabotnata masa (samo dekor, bez kolajderi).
    private GameObject Decor(string name, Vector3 pos, Vector3 size, Color color)
    {
        var obj = CreateCube(name, pos, size, color);
        var col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        return obj;
    }

    private void DecorBottle(string name, Vector3 pos, Vector3 scale, Color color)
    {
        var bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bottle.name = name;
        bottle.transform.position = pos;
        bottle.transform.localScale = scale;
        bottle.GetComponent<Renderer>().material = NewMaterial(color);
        var col = bottle.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    // Stol: sedishte, potpiralka i dve strani (samo dekor)
    private void Chair(Vector3 pos, float yaw, Color color)
    {
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var legs = new Color(.25f, .28f, .32f);
        void Part(Vector3 offset, Vector3 size, Color c)
        {
            var part = Decor("Chair", pos + rot * offset, size, c);
            part.transform.rotation = rot;
        }
        Part(new Vector3(0f, .50f, 0f), new Vector3(.55f, .07f, .55f), color);      // sedishte
        Part(new Vector3(0f, .84f, .25f), new Vector3(.55f, .60f, .05f), color);    // potpiralka
        Part(new Vector3(-.24f, .23f, 0f), new Vector3(.05f, .46f, .45f), legs);    // levo
        Part(new Vector3(.24f, .23f, 0f), new Vector3(.05f, .46f, .45f), legs);     // desno
    }

    private void BuildRoom()
    {
        var side = new Color(.88f, .91f, .94f);
        var trim = new Color(.32f, .38f, .43f);
        var accent = new Color(.22f, .65f, .88f);
        var white = new Color(.96f, .97f, .98f);

        // Zidovi i tavan (vnatreshni strani: x -9 / 10, z -14, y 7.1)
        Decor("Left Wall", new Vector3(-9.1f, 3.5f, -5.6f), new Vector3(.2f, 7.2f, 17.8f), side);
        Decor("Right Wall", new Vector3(10.1f, 3.5f, -5.6f), new Vector3(.2f, 7.2f, 17.8f), side);
        Decor("Rear Wall", new Vector3(.5f, 3.5f, -14.1f), new Vector3(19.4f, 7.2f, .2f), side);
        Decor("Ceiling", new Vector3(.5f, 7.2f, -5.6f), new Vector3(19.4f, .2f, 17.8f), white);

        // Lajsni na dolu i akcent pas na stranicnite zidovi
        Decor("Baseboard Back", new Vector3(.5f, .03f, 2.70f), new Vector3(19.2f, .26f, .06f), trim);
        Decor("Baseboard Left", new Vector3(-8.97f, .03f, -5.6f), new Vector3(.06f, .26f, 17.6f), trim);
        Decor("Baseboard Right", new Vector3(9.97f, .03f, -5.6f), new Vector3(.06f, .26f, 17.6f), trim);
        Decor("Accent Left", new Vector3(-8.97f, 1.1f, -5.6f), new Vector3(.04f, .12f, 17.6f), accent);
        Decor("Accent Right", new Vector3(9.97f, 1.1f, -5.6f), new Vector3(.04f, .12f, 17.6f), accent);
        Decor("Accent Rear", new Vector3(.5f, 1.1f, -13.97f), new Vector3(19f, .12f, .04f), accent);

        // Tavanski svetilki
        foreach (float x in new[] { -4.5f, .5f, 5.5f })
            foreach (float z in new[] { -1f, -8f })
                Decor("Ceiling Light", new Vector3(x, 7.08f, z), new Vector3(2.4f, .04f, .9f), new Color(1f, 1f, .94f));

        // Prozorci na levata strana
        foreach (float z in new[] { -1.5f, -6.5f })
        {
            Decor("Window Frame", new Vector3(-8.96f, 3.9f, z), new Vector3(.06f, 2.5f, 3.1f), white);
            Decor("Window Pane", new Vector3(-8.93f, 3.9f, z), new Vector3(.04f, 2.3f, 2.9f), new Color(.72f, .88f, 1f));
            Decor("Window Bar V", new Vector3(-8.9f, 3.9f, z), new Vector3(.05f, 2.3f, .08f), white);
            Decor("Window Bar H", new Vector3(-8.9f, 3.9f, z), new Vector3(.05f, .08f, 2.9f), white);
        }

        // Plakat za bezbednost na zadniot zid (levo od tablata)
        Decor("Poster Board", new Vector3(-6.6f, 3.6f, 2.69f), new Vector3(2.6f, 3.4f, .04f), new Color(.98f, .98f, .96f));
        Decor("Poster Header", new Vector3(-6.6f, 4.95f, 2.665f), new Vector3(2.6f, .55f, .02f), new Color(.82f, .22f, .18f));
        var posterTitle = AddPanelText("BEZBEDNOST", new Vector3(-6.6f, 5.17f, 2.64f), .07f, FontStyle.Bold);
        posterTitle.anchor = TextAnchor.UpperCenter;
        posterTitle.color = Color.white;
        FitText(posterTitle, 2.2f, .34f);
        var posterText = AddPanelText("1. Nosi zastitni ocila\ni rakavici.\n\n2. Ne mirisaj i ne\nvkusuvaj hemikalii.\n\n3. Raboti vnimatelno\ni bavno.\n\n4. Po rabota izmij\ngi racete.",
            new Vector3(-7.75f, 4.55f, 2.64f), .05f, FontStyle.Bold);
        FitText(posterText, 2.3f, 2.5f);

        // Orman so shishinja na desnata strana
        Decor("Cabinet Body", new Vector3(8.2f, 1.85f, 2.4f), new Vector3(2.4f, 3.7f, .6f), new Color(.55f, .62f, .68f));
        foreach (float x in new[] { 7.6f, 8.8f })
        {
            Decor("Cabinet Glass", new Vector3(x, 2.65f, 2.085f), new Vector3(1.1f, 1.8f, .03f), new Color(.80f, .92f, .98f));
            Decor("Cabinet Door", new Vector3(x, .85f, 2.085f), new Vector3(1.1f, 1.35f, .03f), new Color(.40f, .47f, .52f));
        }
        Decor("Cabinet Handle", new Vector3(8.15f, 1.2f, 2.07f), new Vector3(.03f, .4f, .03f), trim);
        Decor("Cabinet Handle", new Vector3(8.25f, 1.2f, 2.07f), new Vector3(.03f, .4f, .03f), trim);
        DecorBottle("Cabinet Bottle", new Vector3(7.5f, 3.95f, 2.4f), new Vector3(.3f, .25f, .3f), new Color(.80f, .50f, .15f));
        DecorBottle("Cabinet Bottle", new Vector3(8.2f, 3.95f, 2.4f), new Vector3(.3f, .25f, .3f), new Color(.30f, .65f, .40f));
        DecorBottle("Cabinet Bottle", new Vector3(8.9f, 3.95f, 2.4f), new Vector3(.3f, .25f, .3f), new Color(.30f, .50f, .85f));

        // Tepih pod rabotnata zona
        Decor("Floor Mat", new Vector3(.5f, -.085f, -2.5f), new Vector3(13f, .03f, 7f), new Color(.34f, .41f, .46f));

        // Stolovi od strani na masata (okrenati kon masata)
        var seat = new Color(.25f, .50f, .75f);
        Chair(new Vector3(-4.3f, -.07f, -.3f), -90f, seat);
        Chair(new Vector3(3.8f, -.07f, -.3f), 90f, seat);

        // Zidn chasovnik na zadniot zid (10:10)
        var clock = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        clock.name = "Wall Clock";
        clock.transform.position = new Vector3(8.2f, 5.6f, 2.67f);
        clock.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        clock.transform.localScale = new Vector3(.95f, .03f, .95f);
        clock.GetComponent<Renderer>().material = NewMaterial(new Color(.97f, .97f, .95f));
        var clockCol = clock.GetComponent<Collider>();
        if (clockCol != null) Destroy(clockCol);
        Decor("Clock Rim", new Vector3(8.2f, 5.6f, 2.69f), new Vector3(1.05f, 1.05f, .02f), trim);
        foreach (var hand in new[] { (305f, .22f), (60f, .32f) })
        {
            float rad = hand.Item1 * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            var h = Decor("Clock Hand", new Vector3(8.2f, 5.6f, 2.645f) + dir * (hand.Item2 / 2f),
                new Vector3(.04f, hand.Item2, .01f), new Color(.1f, .1f, .12f));
            h.transform.rotation = Quaternion.Euler(0f, 0f, -hand.Item1);
        }

        // Aparat za gasenje pozhar
        DecorBottle("Extinguisher", new Vector3(9.7f, .3f, 2.55f), new Vector3(.28f, .4f, .28f), new Color(.85f, .15f, .12f));
        DecorBottle("Extinguisher Top", new Vector3(9.7f, .76f, 2.55f), new Vector3(.12f, .06f, .12f), new Color(.1f, .1f, .12f));

        // Dopolnitelna klupa so stakleni sadovi na left zid
        Decor("Side Bench", new Vector3(-8.2f, .35f, -6f), new Vector3(1.4f, .9f, 6f), new Color(.76f, .49f, .29f));
        Decor("Side Bench Top", new Vector3(-8.2f, .84f, -6f), new Vector3(1.5f, .06f, 6.1f), new Color(.58f, .34f, .20f));
        var ware = new[]
        {
            new Color(.30f, .65f, .90f), new Color(.85f, .75f, .25f),
            new Color(.35f, .75f, .45f), new Color(.80f, .40f, .40f)
        };
        for (int i = 0; i < ware.Length; i++)
            DecorBottle("Side Bench Beaker", new Vector3(-8.2f, 1.07f, -4.3f - i), new Vector3(.26f, .2f, .26f), ware[i]);
        Decor("Chemical Box", new Vector3(-8.2f, 1.02f, -8.6f), new Vector3(.6f, .3f, .5f), new Color(.88f, .78f, .55f));
    }

    private GameObject ConsoleBlock(Transform parent, string name, Vector3 position, Vector3 size, Color color)
    {
        var block = CreateCube(name, position, size, color);
        block.transform.SetParent(parent, false);
        return block;
    }

    private TextMesh ConsoleText(Transform parent, string text, Vector3 position, float size, float width, float height)
    {
        var mesh = AddPanelText(text, position, size, FontStyle.Bold);
        mesh.transform.SetParent(parent, false);
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        FitText(mesh, width, height);
        return mesh;
    }

    private void CreateShaker()
    {
        var machine = new GameObject("Orbital shaker").transform;
        machine.position = beakerHome - Vector3.up * .61f;
        var graphite = new Color(.22f,.24f,.27f);
        ConsoleBlock(machine, "Shaker feet", new Vector3(0,.025f,0), new Vector3(.89f,.05f,.68f), graphite);
        ConsoleBlock(machine, "Shaker housing", new Vector3(0,.135f,0), new Vector3(.98f,.245f,.76f), new Color(.67f,.69f,.71f));
        shakerTray = ConsoleBlock(machine, "Shaker platform", new Vector3(0,.27f,0), new Vector3(.88f,.06f,.7f), new Color(.38f,.4f,.43f)).transform;
        trayHome = shakerTray.position;
        var face = new GameObject("Mix switch").transform;
        face.SetParent(machine, false);
        face.localPosition = new Vector3(0,.14f,-.383f);
        face.localScale = Vector3.one * .75f;
        var key = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        key.transform.SetParent(face, false);
        key.transform.localRotation = Quaternion.Euler(-90,0,0);
        key.transform.localScale = new Vector3(.31f,.036f,.31f);
        key.GetComponent<Renderer>().material = NewMaterial(new Color(.16f,.39f,.09f));
        var action = key.AddComponent<LabActionButton>();
        action.Lab = this;
        action.Action = "mix";
        var whisk = new GameObject("Whisk").transform;
        whisk.SetParent(face, false);
        whisk.localPosition = Vector3.back * .042f;
        var whiskInk = NewMaterial(Color.white);
        void Draw(params Vector3[] points)
        {
            TubeStroke(whisk, whiskInk, .0055f, points);
        }
        Draw(new(.013f,.032f),new(.055f,.106f),new(.074f,.112f),new(.089f,.098f),
            new(.086f,.081f),new(.043f,.016f),new(.013f,.032f));
        Draw(new(.013f,.032f),new(-.057f,-.035f),new(-.063f,-.059f),new(-.046f,-.076f),
            new(-.013f,-.075f),new(.012f,-.055f),new(.043f,.016f));
        Draw(new(.028f,.024f),new(-.04f,-.074f));
        Draw(new(.035f,.02f),new(-.016f,-.074f));
        Draw(new(-.043f,.011f),new(-.089f,-.004f),new(-.11f,-.03f),new(-.097f,-.058f),
            new(-.062f,-.074f),new(-.01f,-.078f),new(.035f,-.067f),new(.052f,-.045f),new(.044f,-.029f));
        Draw(new(.063f,.008f),new(.097f,-.011f),new(.11f,-.039f),new(.094f,-.076f),new(.052f,-.102f));
    }

    private Transform Icon(string action, float x)
    {
        var icon = new GameObject(action);
        icon.transform.position = new Vector3(x, 2.54f, 1.94f);
        icon.AddComponent<BoxCollider>().size = new Vector3(.53f,.5f,.05f);
        var button = icon.AddComponent<LabActionButton>();
        button.Lab = this;
        button.Action = action;
        return icon.transform;
    }

    private GameObject Stroke(Transform parent, params Vector3[] points)
    {
        var stroke = TubeStroke(parent, iconInk, .017f, points);
        stroke.transform.localScale = Vector3.one * .8f;
        return stroke;
    }

    // Sweep round profiles along the symbol paths so both eyes see the same geometry.
    private static GameObject TubeStroke(Transform parent, Material material, float radius, Vector3[] points)
    {
        const int sides = 10;
        bool closed = points[0] == points[points.Length - 1];
        int count = closed ? points.Length - 1 : points.Length;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int prev = i == 0 ? (closed ? count - 1 : 0) : i - 1;
            int next = i == count - 1 ? (closed ? 0 : i) : i + 1;
            Vector3 tangent = ((points[i] - points[prev]).normalized + (points[next] - points[i]).normalized).normalized;
            Vector3 side = Vector3.Cross(Vector3.forward, tangent);
            for (int j = 0; j < sides; j++)
            {
                float angle = j * 2f * Mathf.PI / sides;
                vertices.Add(points[i] + radius * (Mathf.Cos(angle) * side + Mathf.Sin(angle) * Vector3.forward));
                if (next == i) continue;
                int k = (j + 1) % sides;
                int a = i * sides, b = next * sides;
                triangles.AddRange(new[] {a+j,a+k,b+j, a+k,b+k,b+j});
            }
        }
        if (!closed)
        {
            int last = (count - 1) * sides;
            for (int j = 1; j < sides - 1; j++)
                triangles.AddRange(new[] {0,j+1,j, last,last+j,last+j+1});
        }
        var mesh = new Mesh { name = "Raised symbol" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        var obj = new GameObject("Symbol");
        obj.transform.SetParent(parent, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return obj;
    }

    private void Arc(Transform parent, float x, float radius, float start, float end)
    {
        var points = new Vector3[33];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.Lerp(start,end,i/32f) * Mathf.Deg2Rad;
            points[i] = new Vector3(x + radius*Mathf.Cos(angle), radius*Mathf.Sin(angle), 0);
        }
        Stroke(parent, points);
    }

    private void CreateIcons()
    {
        iconInk = NewIconMaterial(new Color(.29f,.46f,.54f,.58f));
        var sound = Icon("sound", -3.15f);
        Stroke(sound, new(-.19f,-.05f), new(-.19f,.05f), new(-.12f,.05f), new(-.025f,.15f),
            new(-.025f,-.15f), new(-.12f,-.05f), new(-.19f,-.05f));
        for (int i = 1; i <= 3; i++) Arc(sound,-.025f,.075f*i,-43,43);
        muteSlash = Stroke(sound, new(-.19f,-.18f), new(.19f,.18f));
        muteSlash.SetActive(false);
        var reset = Icon("reset", -2.53f);
        Arc(reset,0,.16f,145,450);
        Stroke(reset,new(.055f,.215f),new(0,.16f),new(.055f,.105f));
    }

    private void FitText(TextMesh text, float width, float height, bool wrap = false)
    {
        var fit = text.gameObject.AddComponent<LabTextBounds>();
        fit.Configure(width, height, wrap);
    }

        private void SetupVrMode()
        {
            vrController = gameObject.AddComponent<VrGazeController>();

            // Pravi headset (Quest) preku OpenXR
            if (UnityEngine.XR.XRSettings.isDeviceActive)
            {
                SetupHeadset();
                vrController.ConfigureHeadset(mainCamera);
                Log("Quest rezim. Nasoci kontroler i pritisni trigger za izbor.");
                return;
            }

            // Cardboard / desktop rezim, isto kako prethodno
            vrController.Configure(mainCamera);
            bool startInVr = Application.isMobilePlatform;
            vrController.SetVrEnabled(startInVr);
            if (startInVr)
            {
                Log("VR 3D Box rezim e vklucen. Gledaj vo objekt za izbor.");
            }
        }

        private void SetupHeadset()
        {
            // Prirodna startna pozicija: ochite se na fiksna visina (EyeHeight) bez razlika
            // dali sedis ili stoish, a pogledot e ramno kon sredinata na laboratorijata,
            // pa ne treba da gledash gore-dolu. Ako e poblisku/podaleku, smeni StartZ.
            const float EyeHeight = 2.8f;
            const float StartX = .55f;
            const float StartZ = -6.5f;
            var rig = new GameObject("XR Rig").transform;
            rig.position = new Vector3(StartX, EyeHeight, StartZ);
            mainCamera.transform.SetParent(rig, false);
            mainCamera.transform.localPosition = Vector3.zero;
            mainCamera.transform.localRotation = Quaternion.identity;
            mainCamera.nearClipPlane = .05f;

            // Device (eye-level) origin: visinata na ochite = visinata na rig-ot
            var subsystems = new List<UnityEngine.XR.XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            bool deviceOrigin = false;
            foreach (var s in subsystems)
                if (s.TrySetTrackingOriginMode(UnityEngine.XR.TrackingOriginModeFlags.Device)) deviceOrigin = true;

            // Ako Device ne e dostapen, headset-ot meri od pod: spushti go rig-ot za prosechna visina na glava
            if (!deviceOrigin) rig.position += Vector3.down * 1.6f;

            // Head tracking
            var tpd = mainCamera.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            var pos = new UnityEngine.InputSystem.InputAction(binding: "<XRHMD>/centerEyePosition");
            var rot = new UnityEngine.InputSystem.InputAction(binding: "<XRHMD>/centerEyeRotation");
            pos.Enable();
            rot.Enable();
            tpd.positionInput = new UnityEngine.InputSystem.InputActionProperty(pos);
            tpd.rotationInput = new UnityEngine.InputSystem.InputActionProperty(rot);
        }

    private void ToggleVrMode()
    {
        if (vrController == null) return;
        vrController.SetVrEnabled(!vrController.IsVrEnabled);
        Log(vrController.IsVrEnabled ? "VR 3D Box rezim e vklucen. Gledaj vo objekt za izbor." : "VR rezim e isklucen. Koristi gluvce i tastatura.");
    }

    private GameObject CreateCube(string name, Vector3 pos, Vector3 scale, Color color)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.position = pos;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().material = NewMaterial(color);
        return obj;
    }

    private void CreateBeaker(Vector3 pos)
    {
        var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        glass.name = "Beaker";
        glass.transform.position = pos;
        ShapeGlass(glass, .275f, -.31f, .72f);
        glass.GetComponent<Renderer>().material = NewGlassMaterial(new Color(.8f, .95f, 1f, .24f));
        beakerLiquidRenderer = CreateLiquid("Beaker Liquid", pos + new Vector3(0f, -.18f, -.03f), new Vector3(.47f, .22f, .47f));
        // Thin solid layer at the bottom of the liquid (blue precipitate)
        precipitateRenderer = CreateLiquid("Beaker Precipitate", pos + new Vector3(0f, -.37f, -.03f), new Vector3(.46f, .035f, .46f));
        AddLabel("Casa", new Vector3(pos.x, .60f, -1.30f));
    }

    private void CreateTestTube(Vector3 pos)
    {
        var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tube.name = "Test Tube";
        tube.transform.position = pos;
        ShapeGlass(tube, .115f, -.38f, .59f);
        tube.GetComponent<Renderer>().material = NewGlassMaterial(new Color(.8f, .95f, 1f, .22f));
        tubeLiquidRenderer = CreateLiquid("Tube Liquid", pos + new Vector3(0f, -.34f, -.025f), new Vector3(.17f, .24f, .17f));
        AddLabel("Epruveta", new Vector3(pos.x, .60f, -1.30f));
    }

    private void CreateFlask(Vector3 pos)
    {
        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        body.name = "Flask";
        body.transform.position = pos;
        body.transform.localScale = Vector3.one;
        body.GetComponent<SphereCollider>().radius = .36f;
        body.GetComponent<MeshFilter>().mesh = Revolve(new(0,-.33f),new(.14f,-.33f),
            new(.28f,-.23f),new(.36f,-.09f),new(.36f,.03f),new(.30f,.16f),new(.105f,.25f));
        body.GetComponent<Renderer>().material = NewGlassMaterial(new Color(.8f, .95f, 1f, .24f));
        var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        neck.name = "Flask Neck";
        neck.transform.position = pos + new Vector3(0f, .52f, 0f);
        ShapeGlass(neck, .105f, -.28f, .38f);
        neck.GetComponent<Renderer>().material = body.GetComponent<Renderer>().material;
        flaskLiquidRenderer = CreateLiquid("Flask Liquid", pos + new Vector3(0f, -.18f, -.03f), new Vector3(.48f, .16f, .48f));
        flaskLiquidRenderer.GetComponent<MeshFilter>().mesh = Revolve(new(0,-1),new(.26f,-1),
            new(.46f,-.5f),new(.5f,.3f),new(.5f,1),new(0,1));

    }

    private Renderer CreateLiquid(string name, Vector3 pos, Vector3 scale)
    {
        var liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        liquid.name = name;
        liquid.transform.position = pos;
        liquid.transform.localScale = scale;
        liquid.GetComponent<Collider>().enabled = false;
        var renderer = liquid.GetComponent<Renderer>();
        renderer.material = new Material(liquidMaterial);
        renderer.enabled = false;
        liquidRenderers.Add(renderer);
        return renderer;
    }

    private void SetBurnerPower(bool on)
    {
        burnerOn = on;
        flame.SetActive(on);
        powerFace.color = on ? new Color(1f,.09f,.055f) : new Color(.65f,.025f,.025f);
    }

    private void CreateBurner(Vector3 pos)
    {
        Vector3 baseCenter = pos + Vector3.up * .07f;
        CreateCube("Burner Base", baseCenter, new Vector3(.9f, .30f, .5f), new Color(.18f, .22f, .27f));
        var switchPanel = new GameObject("Burner Controls").transform;
        switchPanel.position = baseCenter + new Vector3(-.245f, 0f, -.253f);
        switchPanel.localScale = Vector3.one * .65f;
        var power = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        power.name = "Burner Power";
        power.transform.SetParent(switchPanel, false);
        power.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        power.transform.localScale = new Vector3(.36f,.04f,.36f);
        powerFace = NewMaterial(Color.gray);
        power.GetComponent<Renderer>().sharedMaterial = powerFace;
        var toggle = power.AddComponent<LabActionButton>();
        toggle.Lab = this;
        toggle.Action = "heat";

        // Draw the power symbol without relying on headset font coverage.
        var arc = new Vector3[33];
        for (int i = 0; i < arc.Length; i++)
        {
            float angle = (35f + 290f * i / 32f) * Mathf.Deg2Rad;
            arc[i] = new Vector3(.096f * Mathf.Sin(angle), .096f * Mathf.Cos(angle), -.05f);
        }
        TubeStroke(switchPanel, NewMaterial(Color.white), .012f, arc);
        var stem = ConsoleBlock(switchPanel, "Power stem", new Vector3(0f,.068f,-.046f),
            new Vector3(.024f,.126f,.006f), Color.white);
        stem.GetComponent<Collider>().enabled = false;
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Burner Body";
        var steel = new Color(.25f,.29f,.33f);
        CreateCube("Flask stand", pos + new Vector3(0,.52f,.21f), new Vector3(.055f,.64f,.055f), steel);
        var ring = new GameObject("Flask support ring");
        ring.transform.position = flaskHome - Vector3.up * .34f;
        ring.AddComponent<MeshFilter>().sharedMesh = Revolve(new(.12f,-.01f),new(.23f,-.01f),
            new(.23f,.01f),new(.12f,.01f),new(.12f,-.01f));
        ring.AddComponent<MeshRenderer>().sharedMaterial = NewMaterial(steel);
        body.transform.position = pos + new Vector3(0f, .32f, 0f);
        body.transform.localScale = new Vector3(.22f, .34f, .22f);
        body.GetComponent<Renderer>().material = NewMaterial(new Color(.36f, .41f, .48f));
        flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        flame.transform.position = pos + new Vector3(0f, .82f, 0f);
        flame.transform.localScale = new Vector3(.22f, .48f, .22f);
        flame.GetComponent<Renderer>().material = NewMaterial(new Color(1f, .47f, .08f, .85f));
        SetBurnerPower(false);
        ConsoleBlock(switchPanel, "Thermometer bezel", new Vector3(.55f,0,0), new Vector3(.64f,.32f,.09f), new Color(.32f,.36f,.39f));
        ConsoleBlock(switchPanel, "Temperature LCD", new Vector3(.55f,0,-.052f), new Vector3(.57f,.25f,.02f), new Color(.025f,.09f,.11f));
        temperatureText = ConsoleText(switchPanel, "22 °C", new Vector3(.55f,0,-.07f), .045f,.51f,.2f);
        temperatureText.color = new Color(.54f,1f,.82f);
        AddLabel("Plamenik", new Vector3(pos.x, .60f, -1.30f));
    }

    private void CreateScale(Vector3 pos)
    {
        const float displayWidth = .78f;
        CreateCube("Scale", pos, new Vector3(2.0f * displayWidth, .28f, .6f), new Color(.36f, .41f, .48f));
        var tray = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trayTarget = tray.transform;
        dropMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(dropMarker.GetComponent<Collider>());
        dropMarker.transform.localScale = new Vector3(.62f,.012f,.62f);
        dropMarker.GetComponent<Renderer>().material = NewMaterial(Color.cyan);
        dropMarker.SetActive(false);
        tray.name = "Scale Weighing Tray";
        tray.transform.position = pos + Vector3.up * .155f;
        tray.transform.localScale = new Vector3(.7f, .015f, .48f);
        tray.GetComponent<Renderer>().material = NewMaterial(new Color(.36f, .41f, .48f));

        var controls = new GameObject("Scale Display and Controls").transform;
        controls.position = pos + new Vector3(0f, .05f, -.302f);
        controls.localScale = new Vector3(displayWidth, .88f, .88f);
        var panel = CreateCube("Scale Control Housing", Vector3.zero, new Vector3(2.0f, .42f, .06f), new Color(.36f, .41f, .48f));
        panel.transform.SetParent(controls, false);
        var screen = CreateCube("Scale LCD", new Vector3(-.2f, 0f, -.04f), new Vector3(1.44f, .34f, .025f), new Color(.63f, .72f, .61f));
        screen.transform.SetParent(controls, false);
        scaleScreen = screen.GetComponent<Renderer>();
        scaleDisplay = AddPanelText("0.0 g", Vector3.zero, .045f, FontStyle.Bold);
        scaleDisplay.transform.SetParent(controls, false);
        scaleDisplay.anchor = TextAnchor.MiddleCenter;
        scaleDisplay.transform.localPosition = new Vector3(-.67f, 0f, -.065f);
        scaleDisplay.fontStyle = FontStyle.Bold;
        scaleDisplay.color = Color.black;
        FitText(scaleDisplay, .46f, .2f);
        BuildHistory(controls);
        CreateScaleButton(controls, "+", "scaleUp", new Vector3(.875f, 0f, -.05f));
        CreateScaleButton(controls, "-", "scaleDown", new Vector3(.645f, 0f, -.05f));
        // Golem ekran na zidot nad vagata: gramovite se gledaat od daleku
        float wx = pos.x - .5f;
        Decor("Scale Wall Display Frame", new Vector3(wx, 1.70f, 2.66f), new Vector3(1.5f, .88f, .06f), new Color(.16f, .19f, .23f));
        var wallLcd = Decor("Scale Wall Display", new Vector3(wx, 1.70f, 2.62f), new Vector3(1.4f, .78f, .03f), new Color(.63f, .72f, .61f));
        bigScreen = wallLcd.GetComponent<Renderer>();
        var wallTitle = AddPanelText("VAGA", new Vector3(wx - .64f, 2.06f, 2.59f), .12f, FontStyle.Bold);
        FitText(wallTitle, .4f, .12f);
        bigReading = AddPanelText("0.0 g", new Vector3(wx, 1.74f, 2.59f), .5f, FontStyle.Bold);
        bigReading.anchor = TextAnchor.MiddleCenter;
        bigReading.alignment = TextAlignment.Center;
        FitText(bigReading, 1.3f, .38f);
        bigGoal = AddPanelText("", new Vector3(wx, 1.43f, 2.59f), .2f, FontStyle.Bold);
        bigGoal.anchor = TextAnchor.MiddleCenter;
        bigGoal.alignment = TextAlignment.Center;
        FitText(bigGoal, 1.3f, .15f);
        AddLabel("Vaga", new Vector3(pos.x, .60f, -1.30f));
    }

    private void CreateScaleButton(Transform controls, string label, string action, Vector3 position)
    {
        var button = CreateCube("Scale " + action, position, new Vector3(.21f, .30f, .07f), new Color(.18f, .22f, .27f));
        button.transform.SetParent(controls, false);
        var clickable = button.AddComponent<LabActionButton>();
        clickable.Lab = this;
        clickable.Action = action;
        var text = AddPanelText(label, Vector3.zero, .15f, FontStyle.Bold);
        text.transform.SetParent(controls, false);
        text.transform.localPosition = position + new Vector3(0f, 0f, -.045f);
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = Color.white;
        FitText(text, .16f, .24f);
    }

    private void CreateSubstanceJar(string key, Vector3 pos)
    {
        var jar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        jar.name = substances[key].Name;
        jars[key] = jar.transform;
        jarHomes[key] = pos;
        jar.transform.position = pos;
        ShapeGlass(jar, .19f, -.42f, .42f);
        var fill = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(fill.GetComponent<Collider>());
        fill.transform.SetParent(jar.transform, false);
        fill.transform.localScale = new Vector3(.34f,.30f,.34f);
        fill.transform.localPosition = Vector3.down * .08f;
        fill.GetComponent<Renderer>().material = NewMaterial(substances[key].Color);
        jar.GetComponent<Renderer>().material = NewGlassMaterial(new Color(.7f,.9f,1f,.24f));
        var clickable = jar.AddComponent<ClickableSubstance>();
        clickable.Key = key;
        clickable.Lab = this;
        AddLabel(substances[key].Name, pos + Vector3.up * .55f);
    }

    private void CreateActionButton(string label, string action, Vector3 pos)
    {
        var button = CreateCube("Button " + label, pos, new Vector3(.68f, .18f, .08f), label == "Mesaj" ? new Color(.08f, .45f, .42f) : new Color(.88f, .93f, .96f));
        var actionButton = button.AddComponent<LabActionButton>();
        actionButton.Action = action;
        actionButton.Lab = this;
        AddPanelText(label, pos + new Vector3(-.24f, .065f, -.07f), .030f, FontStyle.Bold);
    }

    private void AddLabel(string text, Vector3 pos)
    {
        float width = pos.y > 3f ? .78f : 1.02f;
        var plate = CreateCube("Nameplate " + text, pos, new Vector3(width, .25f, .04f), new Color(.96f, .92f, .85f));
        plate.transform.rotation = Quaternion.Euler(22f, 0f, 0f);
        var label = new GameObject("Label " + text);
        label.transform.position = pos + plate.transform.rotation * new Vector3(0f, 0f, -.028f);
        var mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.fontSize = 96;
        mesh.characterSize = .044f * 40f / 96f;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.color = Color.black;
        label.transform.rotation = plate.transform.rotation;
        FitText(mesh, width - .1f, .16f);
    }

    private TextMesh AddPanelText(string text, Vector3 pos, float size, FontStyle style)
    {
        var label = new GameObject("Panel Text");
        label.transform.position = pos;
        label.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        var mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.fontSize = 96;          // 2x poostra rasterizacija
        mesh.characterSize = size * .5f; // ista goleminna na ekran
        mesh.anchor = TextAnchor.UpperLeft;
        mesh.alignment = TextAlignment.Left;
        mesh.fontStyle = style;
        mesh.color = new Color(.06f, .09f, .12f);
        return mesh;
    }

    // Emits upward from a world position, sized to fit inside the glass.
    private ParticleSystem CreateParticle(string name, Vector3 worldPos, Color color,
        float size, float speed, float radius, float lifetime, float rate)
    {
        var obj = new GameObject(name);
        obj.transform.position = worldPos;
        obj.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // shape cone points up

        var ps = obj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.startColor = color;
        main.startSize = size;
        main.startSpeed = speed;
        main.startLifetime = lifetime;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 3f;
        shape.radius = radius;

        // Fixes magenta: Sprites/Default works in both Built-in and URP
        var r = obj.GetComponent<ParticleSystemRenderer>();
        if (particleMesh == null)
            particleMesh = Revolve(new(0,-.5f),new(.35f,-.35f),new(.5f,0),new(.35f,.35f),new(0,.5f));
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = particleMesh;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        r.material = new Material(shader);

        return ps;
    }

    private Material NewMaterial(Color color)
    {
        var shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader);
        mat.color = color;
        return mat;
    }

    private Material NewGlassMaterial(Color color)
    {
        // Keep the glass pass in Android builds independently of Standard shader variants.
        var shader = Resources.Load<Shader>("LabGlass");
        if (shader != null && shader.isSupported)
            return new Material(shader) { color = color };

        Debug.LogWarning("LabGlass unavailable. Using transparent sprite shading for glass.");
        return new Material(Shader.Find("Sprites/Default")) { color = color };
    }

    private Material NewIconMaterial(Color color)
    {
        var mat = NewMaterial(color);
        mat.SetFloat("_Mode", 3f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        return mat;
    }

    public void SelectSubstance(string key)
    {
        if (animating || reacting) return;
        if (inFlask) { Log("Rastvorot e vo kolba. Reset za nov eksperiment."); return; }
        if (tubeHasSample) { Log("Prvo izmeri i dodaj go primerokot od epruveta."); return; }
        StartCoroutine(FillTube(key));
    }

    private IEnumerator FillTube(string key)
    {
        animating = true;
        selectedKey = key;
        selectedText.text = substances[key].Name + " e izbrana.";
        Transform jar = jars[key];
        Vector3 aboveTube = tubeHome + new Vector3(.35f, 1.35f, 0f);
        yield return MoveEquipment(jar, aboveTube, Quaternion.Euler(0f, 0f, 110f));
        yield return PourAnimation(jar, Vector3.up * .42f, tubeRig, new Vector3(0f, .59f, 0f), substances[key].Color);
        tubeSampleKey = key;
        tubeHasSample = true;
        sampleMeasured = false;
        ShowTubeSample(substances[key].Color);
        yield return MoveEquipment(jar, jarHomes[key], Quaternion.identity);
        Log("Primerokot e vo epruveta. Povleci epruveta na vaga.");
        animating = false;
        Beep(620f, .08f);
    }

    public void GazeTube()
    {
        if (sampleMeasured) PourSelected();
        else MeasureSelected();
    }

    public void RunAction(string action)
    {
        if (action == "sound") { ToggleSound(); return; }
        if (action != "reset" && (animating || reacting)) return;
        if (action == "scaleUp") AdjustMeasurement(.1f);
        if (action == "scaleDown") AdjustMeasurement(-.1f);
        if (action == "measure") MeasureSelected();
        if (action == "pour") PourSelected();
        if (action == "mix") Mix();
        if (action == "heat") ToggleHeat();

        if (action == "reset") ResetExperiment();
    }

    private void MeasureSelected()
    {
        if (animating || reacting) return;
        if (!tubeHasSample)
        {
            Log("Prvo izberi supstancija za merenje.");
            return;
        }
        if (sampleMeasured) return;
        StartCoroutine(WeighTube());
    }

    private IEnumerator WeighTube()
    {
        animating = true;
        yield return MoveEquipment(tubeRig, trayTarget.position + Vector3.up * .395f, Quaternion.identity);
        yield return new WaitForSeconds(.4f);
        float grams = substances[tubeSampleKey].Grams + Random.Range(-.3f, .3f);
        measuredGrams = Mathf.Round(grams * 10f) / 10f;
        sampleMeasured = true;
        UpdateScaleDisplay();
        UpdateSampleLevel();
        Log("Izmereno: " + measuredGrams.ToString("0.0") + " g. +/- za kolicina, povleci vo casa.");
        animating = false;
        Beep(780f, .08f);
    }

    private void PourSelected()
    {
        if (animating || reacting) return;
        if (!tubeHasSample || !sampleMeasured)
        {
            Log("Izberi supstancija za polnenje na epruvetata, potoa povleci epruveta na vaga.");
            return;
        }
        StartCoroutine(PourTube());
    }

    private IEnumerator PourTube()
    {
        animating = true;
        yield return MoveEquipment(tubeRig, beakerHome + new Vector3(.65f, 1.1f, 0f), Quaternion.Euler(0f, 0f, 105f));
        yield return PourAnimation(tubeRig, new Vector3(0f, .59f, 0f), beakerRig, new Vector3(0f, .6f, 0f), substances[tubeSampleKey].Color);
        vessel.Add(tubeSampleKey);
        if (!vesselAmounts.ContainsKey(tubeSampleKey)) vesselAmounts[tubeSampleKey] = 0f;
        vesselAmounts[tubeSampleKey] += measuredGrams;
        AddBeakerLayer(substances[tubeSampleKey].Color, measuredGrams);
        string addedName = substances[tubeSampleKey].Name;
        float addedGrams = measuredGrams;
        ClearTubeSample();
        yield return MoveEquipment(tubeRig, tubeHome, Quaternion.identity);
        measuredGrams = 0f;
        UpdateScaleDisplay();
        animating = false;
        Log(addedName + ": " + addedGrams.ToString("0.0") + " g od epruveta se dodadeni vo casa.");
        Beep(420f, .12f);
    }

    // Reads the key from gemini_key.txt in the project root (add it to .gitignore!)
    private string LoadApiKey()
    {
        try
        {
            string path = Path.Combine(Application.dataPath, "..", "gemini_key.txt");
            if (File.Exists(path)) return File.ReadAllText(path).Trim();
        }
        catch (System.Exception) { }

        var asset = Resources.Load<TextAsset>("gemini_key");
        return asset != null ? asset.text.Trim() : "";
    }

    private void Mix()
    {
        if (animating || reacting) return;
        if (inFlask) { Log("Mesanjeto se pravi vo casa pred prefrlanje."); return; }
        if (vessel.Count < 2)
        {
            Log("Za reakcija se potrebni najmalku dve supstancii vo sadot.");
            return;
        }
        if (reacting) return;

        StartCoroutine(MixAnimated());
    }

    private IEnumerator MixAnimated()
    {
        StopReactionSound();
        animating = true;
        Transform container = beakerRig;
        Vector3 home = container.position;
        Color blend = MixColors();
        const float duration = 1.4f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = elapsed / duration;
            float angle = t * Mathf.PI * 10f;
            Vector3 offset = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (.055f * Mathf.Sin(Mathf.PI*t));
            container.position = home + offset;
            if (!inFlask)
            {
                shakerTray.position = trayHome + offset;
                for (int j = 0; j < layerColors.Count; j++)
                    beakerLayers[j].material.color = Color.Lerp(layerColors[j], blend, t);
            }
            yield return null;
        }
        container.position = home;
        shakerTray.position = trayHome;
        UpdateBeakerLiquid(MixColors());
        animating = false;
        if (!TryStaticReaction()) yield return MixWithLlm();
    }

    private void ClearReactionEffects()
    {
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (precipitateRenderer != null) precipitateRenderer.enabled = false;
        LayoutReactionLayers();
    }

    // Kolku od celnata kolicina e dodadeno vo casata (1.0 = tocno)
    private float Frac(string key)
    {
        return vesselAmounts.TryGetValue(key, out float g) && substances.ContainsKey(key) ? g / substances[key].Grams : 0f;
    }

    // Board-only state. A new addition invalidates the previous result.
    private string mixedResult;
    private bool heatSummaryShown;
    private const string RestartHint = "Pritisni reset za nova reakcija.";

    private bool CanDemonstrateHeat()
    {
        return vesselAmounts.Count == 2 && vesselAmounts.ContainsKey("copper") && vesselAmounts.ContainsKey("base");
    }

    private void ShowMixResult(string result, bool reaction = true)
    {
        mixedResult = result;
        selectedText.text = reaction ? "Reakcijata zavrsi." : "Mesanjeto zavrsi.";
        logText.text = result;
        hint.text = CanDemonstrateHeat()
            ? "Prefrli vo kolba i zagrej ili pritisni reset za nova reakcija."
            : RestartHint;
    }

    private string FlaskSummary()
    {
        if (mixedResult != null) return mixedResult;
        // Direct transfer skips the shaker. Label predictions separately from observed results.
        if (vesselAmounts.Count == 1) return "Vo kolbata ima edna supstancija.";
        if (vesselAmounts.Count != 2) return "Produktite na smesata ne se potvrdeni.";
        if (vesselAmounts.ContainsKey("acid") && vesselAmounts.ContainsKey("base"))
            return "Ocekuvana neutralizacija vo kolba. Produkti - NaCl i H2O.";
        if (vesselAmounts.ContainsKey("acid") && vesselAmounts.ContainsKey("carbonate"))
            return "Ocekuvana reakcija na kiselina i karbonat. Produkti - NaCl, H2O i CO2.";
        if (CanDemonstrateHeat()) return "Se ocekuva talog od Cu(OH)2 i Na2SO4 vo rastvor.";
        return DescribeOtherMixture("");
    }

    private void ShowHeatResult(bool stillOn)
    {
        heatSummaryShown = true;
        selectedText.text = stillOn
            ? "Zagrevanjeto zavrsi. Iskluci go plamenikot."
            : "Zagrevanjeto zavrsi. Plamenikot e isklucen.";
        if (CanDemonstrateHeat())
        {
            logText.text = "Ocekuvano termicko razlozuvanje na Cu(OH)2. Produkti - bakar(II) oksid (CuO) i voda (H2O). Na2SO4 ostanuva vo rastvor.";
            hint.text = "Reakcijata zavrsi. " + RestartHint;
        }
        else
        {
            logText.text = FlaskSummary() + " Simulacijata ne prikazuva novi produkti od zagrevanjeto.";
            hint.text = RestartHint;
        }
    }

    private string DescribeOtherMixture(string description)
    {
        if (vesselAmounts.Count == 1)
            return "Ista supstancija. Nema novi produkti.";
        if (vesselAmounts.Count == 2 && vesselAmounts.ContainsKey("copper") && vesselAmounts.ContainsKey("carbonate"))
            return "Talozenje. Se ocekuvaat bazen bakar karbonat, natrium sulfat (Na2SO4) i jaglerod dioksid (CO2).";
        if (vesselAmounts.Count == 2)
            return "Pri mesanje vo razreden rastvor nema neto hemiska reakcija i ne se dobivaat novi produkti.";
        return description;
    }

    private bool TryStaticReaction()
    {
        bool hasAcid = vessel.Contains("acid");
        bool hasBase = vessel.Contains("base");
        bool hasCopper = vessel.Contains("copper");
        bool hasCarbonate = vessel.Contains("carbonate");

        if (hasAcid && hasBase)
        {
            ClearReactionEffects();
            float ratio = Frac("acid") / Mathf.Max(.01f, Frac("base"));
            if (ratio > 1.25f)
            {
                UpdateBeakerLiquid(new Color(1f, .88f, .40f, .8f));
                ShowMixResult("Delumna neutralizacija. Se dobivaat natrium hlorid (NaCl) i voda (H2O). Rastvorot ostanuva kisel.");
                PlayReactionSound("low");
                return true;
            }
            if (ratio < .8f)
            {
                UpdateBeakerLiquid(new Color(.55f, .50f, .90f, .8f));
                ShowMixResult("Delumna neutralizacija. Se dobivaat natrium hlorid (NaCl) i voda (H2O). Rastvorot ostanuva bazen.");
                PlayReactionSound("low");
                return true;
            }
            UpdateBeakerLiquid(new Color(.60f, .90f, .70f, .8f));
            ShowMixResult("Neutralizacija. Se dobivaat natrium hlorid (NaCl) i voda (H2O). Rastvorot stanuva svetlozelen.");
            PlayReactionSound("chime");
            return true;
        }
        if (hasAcid && hasCarbonate)
        {
            ClearReactionEffects();
            bubbles.Play();
            if (Mathf.Min(Frac("acid"), Frac("carbonate")) >= .6f)
            {
                smoke.Play();
                ShowMixResult("Kiselina i karbonat. Se dobivaat natrium hlorid (NaCl), voda (H2O) i meurcinja od jaglerod dioksid (CO2).");
            }
            else
            {
                ShowMixResult("Kiselina i karbonat. Se dobivaat natrium hlorid (NaCl), voda (H2O) i malku jaglerod dioksid (CO2).");
            }
            PlayReactionSound("fizz");
            return true;
        }
        if (hasCopper && hasBase)
        {
            ClearReactionEffects();
            float strength = Mathf.Min(Frac("copper"), Frac("base"));
            Color deep = new Color(.02f, .12f, .65f, 1f);
            Color light = new Color(.55f, .70f, 1f, 1f);
            UpdateBeakerLiquid(new Color(.03f, .28f, .95f, .88f));
            ShowPrecipitate(Color.Lerp(light, deep, Mathf.Clamp01((strength - .4f) / .6f)));
            ShowMixResult((strength >= .6f ? "Sin talog" : "Malku sin talog") +
                " od bakar(II) hidroksid (Cu(OH)2). Vo rastvorot ostanuva natrium sulfat (Na2SO4).");
            PlayReactionSound("low");
            return true;
        }
        return false;
    }

    private IEnumerator MixWithLlm()
    {
        reacting = true;

        if (string.IsNullOrEmpty(llm.ApiKey))
        {
            Log("Nepoznata reakcija, a nema API kluc (gemini_key.txt). Mala promena na boja.");
            Beep(440f, .1f);
            reacting = false;
            yield break;
        }

        Log("Se presmetuva reakcijata...");
        var names = new List<string>();
        foreach (var entry in vesselAmounts)
            names.Add(chem[entry.Key] + ": " + entry.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " g");

        ReactionResult res = null;
        yield return llm.GetReaction(names, r => res = r);

        if (res == null)
        {
            Log("Greska od LLM: " + llm.LastError);
            Beep(440f, .1f);
        }
        else
        {
            ApplyReaction(res);
        }
        reacting = false;
    }

    private void ApplyReaction(ReactionResult r)
    {
        ClearReactionEffects();
        UpdateBeakerLiquid(new Color(r.liquid_color[0], r.liquid_color[1], r.liquid_color[2], r.liquid_color[3]));
        if (r.gas) { bubbles.Play(); smoke.Play(); }
        if (r.precipitate)
        {
            ShowPrecipitate(new Color(r.precipitate_color[0], r.precipitate_color[1], r.precipitate_color[2], 1f));
        }
        temperature = Mathf.Clamp(temperature + r.temperature_change, 0f, 95f);
        UpdateTemperature();

        PlayReactionSound(r.sound);

        bool formsPrecipitate = vesselAmounts.ContainsKey("copper") && vesselAmounts.ContainsKey("carbonate");
        ShowMixResult(DescribeOtherMixture(r.description), formsPrecipitate);
    }

    private void ToggleHeat()
    {
        if (animating || reacting) return;
        if (vessel.Count == 0)
        {
            Log("Prvo dodaj supstancija vo casa, potoa zagrevaj vo kolba.");
            return;
        }

        if (tubeHasSample) { Log("Prvo dodaj go primerokot."); return; }
        if (!inFlask)
        {
            Log("Prvo prefrli ja sodrzinata od casa vo kolba.");
            return;
        }

        SetBurnerPower(!burnerOn);
        if (burnerOn)
        {
            UpdateFlaskLiquid(Color.Lerp(currentLiquidColor, new Color(1f, .48f, .12f, .82f), .25f));
            temperature = Mathf.Max(temperature, 55f);
            UpdateTemperature();
            heatSummaryShown = false;
            selectedText.text = "Zagrevanjeto e vo tek.";
            logText.text = FlaskSummary();
            hint.text = "Sledi ja temperaturata na plamenikot.";
            heatSmoke.Play();
            Beep(240f, .16f);
        }
        else
        {
            heatSmoke.Stop();
            if (temperature >= 95f) ShowHeatResult(false);
            else
            {
                selectedText.text = "Zagrevanjeto e prekinato.";
                logText.text = FlaskSummary();
                hint.text = "Prodolzi so zagrevanje ili pritisni reset za nova reakcija.";
            }
            Beep(180f, .08f);
        }
    }

    private Transform CreateRig(string name, Vector3 position, params Transform[] parts)
    {
        var rig = new GameObject(name).transform;
        rig.position = position;
        foreach (var part in parts) part.SetParent(rig, true);
        return rig;
    }

    private IEnumerator MoveEquipment(Transform equipment, Vector3 destination, Quaternion rotation, float duration = .7f)
    {
        Vector3 start = equipment.position;
        Quaternion startRotation = equipment.rotation;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            equipment.position = Vector3.Lerp(start, destination, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .25f);
            equipment.rotation = Quaternion.Slerp(startRotation, rotation, t);
            yield return null;
        }
        equipment.SetPositionAndRotation(destination, rotation);
    }

    internal static Renderer CreateSegment(string name, Material material)
    {
        var segment = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        segment.name = name;
        segment.GetComponent<Collider>().enabled = false;
        var renderer = segment.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return renderer;
    }

    internal static void PositionSegment(Renderer segment, Vector3 start, Vector3 end, float diameter)
    {
        Vector3 delta = end - start;
        segment.transform.SetPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, delta));
        segment.transform.localScale = new Vector3(diameter, delta.magnitude * .5f, diameter);
    }

    private IEnumerator PourAnimation(Transform source, Vector3 spout, Transform target, Vector3 opening, Color color)
    {

        pourStream.material.color = color;
        pourStream.enabled = true;
        for (float elapsed = 0f; elapsed < .8f; elapsed += Time.deltaTime)
        {
            PositionSegment(pourStream, source.TransformPoint(spout), target.TransformPoint(opening), .032f);
            yield return null;
        }
        pourStream.enabled = false;
    }

    private IEnumerator TransferToFlask()
    {
        animating = true;
        ClearReactionEffects();
        yield return MoveEquipment(beakerRig, flaskHome + new Vector3(.75f, 1.5f, 0f), Quaternion.Euler(0f, 0f, 100f));
        yield return PourAnimation(beakerRig, new Vector3(0f, .72f, 0f), flaskRig, new Vector3(0f, .9f, 0f), currentLiquidColor);
        beakerLiquidRenderer.enabled = false;
        inFlask = true;
        UpdateFlaskLiquid(currentLiquidColor);
        HideBeakerLayers();
        yield return MoveEquipment(beakerRig, beakerHome, Quaternion.identity);

        smoke.transform.position = flaskRig.position + new Vector3(0f, .45f, 0f);
        bubbles.transform.position = flaskRig.position + new Vector3(0f, -.15f, 0f);
        precipitateRenderer.transform.SetParent(flaskRig, true);
        precipitateRenderer.transform.position = flaskRig.position + new Vector3(0f, -.22f, 0f);
        animating = false;
        selectedText.text = "Preneseno vo kolba.";
        logText.text = mixedResult ?? "Sodrzinata e vo kolbata.";
        hint.text = CanDemonstrateHeat() ? "Vkluci go plamenikot ili pritisni reset za nova reakcija." : RestartHint;
    }

    public void PourIntoFlask()
    {
        if (!animating && !reacting && !inFlask && !tubeHasSample && vessel.Count > 0)
            StartCoroutine(TransferToFlask());
    }

    private void QuickFill(params string[] keys)
    {
        if (animating || reacting) return;
        ResetExperiment();
        foreach (var k in keys)
        {
            vessel.Add(k);
            if (!vesselAmounts.ContainsKey(k)) vesselAmounts[k] = 0f;
            vesselAmounts[k] += substances[k].Grams;
            AddBeakerLayer(substances[k].Color, substances[k].Grams);
        }
        Log("Test: dodadeni se " + string.Join(" + ", keys) + ". Pritisni X za mesanje.");
    }

    private void ToggleSound()
    {
        audioSource.mute = reactionAudioSource.mute = !audioSource.mute;
        muteSlash.SetActive(audioSource.mute);
        if (audioSource.mute) return;
        Beep(880f, .09f);
    }

    private void ResetExperiment()
    {
        StopReactionSound();
        StopAllCoroutines();
        shakerTray.position = trayHome;
        held = null;
        owner = null;
        dropMarker.SetActive(false);
        animating = false;
        reacting = false;
        inFlask = false;
        sampleMeasured = false;
        pourStream.enabled = false;
        tubeRig.SetPositionAndRotation(tubeHome, Quaternion.identity);
        flaskRig.SetPositionAndRotation(flaskHome, Quaternion.identity);
        beakerRig.SetPositionAndRotation(beakerHome, Quaternion.identity);
        foreach (var entry in jars) entry.Value.SetPositionAndRotation(jarHomes[entry.Key], Quaternion.identity);
        smoke.transform.position = beakerHome + new Vector3(0f, .05f, 0f);
        bubbles.transform.position = beakerHome + new Vector3(0f, -.23f, 0f);
        precipitateRenderer.transform.SetParent(beakerRig, true);
        precipitateRenderer.transform.position = beakerHome + new Vector3(0f, -.37f, 0f);
        vessel.Clear();
        vesselAmounts.Clear();
        mixedResult = null;
        heatSummaryShown = false;
        selectedKey = null;
        tubeSampleKey = null;
        tubeHasSample = false;
        temperature = 22f;
        SetBurnerPower(false);
        smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        heatSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        UpdateTemperature();
        ClearLiquids();
        selectedText.text = "Nema izbrana supstancija.";
        measuredGrams = 0f;
        UpdateScaleDisplay();
        Log("Eksperimentot e resetiran.");
    }

    private Color MixColors()
    {
        if (vessel.Count == 0) return new Color(.25f, .68f, .93f, .72f);
        Color color = Color.clear;
        float total = 0f;
        foreach (var entry in vesselAmounts)
        {
            color += substances[entry.Key].Color * entry.Value;
            total += entry.Value;
        }
        color /= total;
        color.a = .78f;
        return color;
    }

    private void HideBeakerLayers()
    {
        foreach (var layer in beakerLayers) layer.enabled = false;
    }

    private void AddBeakerLayer(Color color, float grams)
    {
        if (grams <= 0f) return;
        mixedResult = null;
        layerColors.Add(color);
        layerAmounts.Add(grams);
        currentLiquidColor = MixColors();
        beakerLiquidRenderer.enabled = false;
        HideBeakerLayers();

        float total = 0f;
        foreach (var amount in layerAmounts) total += amount;
        float residueHeight = precipitateRenderer.enabled ? .10f : 0f;
        float bottom = -.275f + residueHeight;
        for (int i = 0; i < layerColors.Count; i++)
        {
            if (i >= beakerLayers.Count)
            {
                var layer = CreateLiquid("Unmixed Layer " + i, Vector3.zero, Vector3.one);
                layer.transform.SetParent(beakerRig, false);
                // Layers are visual only; they must not obstruct equipment interaction.
                Destroy(layer.GetComponent<Collider>());
                beakerLayers.Add(layer);
            }
            float height = (FillHeight(total) - residueHeight) * layerAmounts[i] / total;
            var renderer = beakerLayers[i];
            renderer.transform.localPosition = new Vector3(0f, bottom + height * .5f, 0f);
            renderer.transform.localScale = new Vector3(.47f, height * .5f, .47f);
            Color layerColor = layerColors[i];
            layerColor.a = .88f;
            renderer.material.color = layerColor;
            renderer.enabled = true;
            bottom += height;
        }
    }

    private void ShowPrecipitate(Color color)
    {
        color.a = 1f;
        precipitateRenderer.material.color = color;
        precipitateRenderer.enabled = true;
        LayoutReactionLayers();
    }

    private static float FillHeight(float grams) => Mathf.Clamp(.16f + grams * .029f, .18f, .88f);

    private void LayoutReactionLayers()
    {
        // Unity's cylinder is two units tall: Y scale is half the layer height.
        bool hasResidue = precipitateRenderer != null && precipitateRenderer.enabled;
        float bottom = inFlask ? -.30f : -.275f;
        float grams = 0;
        foreach (float amount in vesselAmounts.Values) grams += amount;
        float totalHeight = inFlask ? Mathf.Clamp(FillHeight(grams) * .55f,.18f,.39f) : FillHeight(grams);
        float residueHeight = hasResidue ? (inFlask ? .08f : .10f) : 0f;
        var liquid = inFlask ? flaskLiquidRenderer : beakerLiquidRenderer;
        if (liquid != null)
        {
            float height = totalHeight - residueHeight;
            liquid.transform.localPosition = new Vector3(0f, bottom + residueHeight + height * .5f, 0f);
            float width = inFlask ? .57f : .47f;
            liquid.transform.localScale = new Vector3(width, height * .5f, width);
        }
        if (hasResidue)
        {
            precipitateRenderer.transform.SetParent(inFlask ? flaskRig : beakerRig, false);
            precipitateRenderer.transform.localPosition = new Vector3(0f, bottom + residueHeight * .5f, 0f);
            float width = inFlask ? .46f : .47f;
            precipitateRenderer.transform.localScale = new Vector3(width, residueHeight * .5f, width);
        }
    }

    private void UpdateBeakerLiquid(Color color)
    {
        HideBeakerLayers();
        layerColors.Clear();
        layerAmounts.Clear();
        float total = 0f;
        foreach (var amount in vesselAmounts.Values) total += amount;
        if (total > 0f)
        {
            layerColors.Add(color);
            layerAmounts.Add(total);
        }
        currentLiquidColor = color;
        liquidMaterial.color = color;
        LayoutReactionLayers();
        if (inFlask) { UpdateFlaskLiquid(color); return; }
        if (beakerLiquidRenderer != null)
        {
            beakerLiquidRenderer.enabled = true;
            beakerLiquidRenderer.material.color = color;
        }
    }

    private void ShowTubeSample(Color color)
    {
        tubeLiquidRenderer.transform.localScale = new Vector3(.17f, .24f, .17f);
        tubeLiquidRenderer.transform.localPosition = new Vector3(0f, -.10f, 0f);
        Color sampleColor = color;
        sampleColor.a = .78f;
        if (tubeLiquidRenderer != null)
        {
            tubeLiquidRenderer.enabled = true;
            tubeLiquidRenderer.material.color = sampleColor;
        }
    }

    private void ClearTubeSample()
    {
        sampleMeasured = false;
        tubeSampleKey = null;
        tubeHasSample = false;
        if (tubeLiquidRenderer != null) tubeLiquidRenderer.enabled = false;
    }

    private void UpdateFlaskLiquid(Color color)
    {
        LayoutReactionLayers();
        if (flaskLiquidRenderer != null)
        {
            flaskLiquidRenderer.enabled = true;
            flaskLiquidRenderer.material.color = color;
        }
    }

    private void ClearLiquids()
    {
        if (precipitateRenderer != null) precipitateRenderer.enabled = false;
        LayoutReactionLayers();
        HideBeakerLayers();
        layerColors.Clear();
        layerAmounts.Clear();
        currentLiquidColor = new Color(.25f, .68f, .93f, .72f);
        liquidMaterial.color = currentLiquidColor;
        foreach (var renderer in liquidRenderers)
        {
            if (renderer != null)
            {
                renderer.enabled = false;
                renderer.material.color = liquidMaterial.color;
            }
        }
    }

    private void UpdateTemperature()
    {
        temperatureText.text = Mathf.RoundToInt(temperature) + " °C";
    }

    private void UpdateScaleDisplay()
    {
        string reading = measuredGrams.ToString("0.0") + " g";
        scaleDisplay.text = reading;

        // Zeleno = tocno, zolto = blisku, crveno = daleku od celta
        Color lcd = new Color(.63f, .72f, .61f);
        string goalText = "";
        if (tubeHasSample && sampleMeasured && tubeSampleKey != null)
        {
            float goalGrams = substances[tubeSampleKey].Grams;
            float off = measuredGrams - goalGrams;
            float dist = Mathf.Abs(off);
            lcd = dist <= GramTolerance ? new Color(.45f, .85f, .45f)
                : dist <= GramNear ? new Color(.95f, .85f, .35f)
                : new Color(.92f, .45f, .38f);
            goalText = "Cel " + goalGrams.ToString("0.0") + " g" +
                (dist <= GramTolerance ? "  -  TOCNO!" : "  (" + (off > 0 ? "-" : "+") + dist.ToString("0.0") + " g)");
        }
        if (scaleScreen != null) scaleScreen.material.color = lcd;
        if (bigScreen != null) bigScreen.material.color = lcd;
        if (bigReading != null) bigReading.text = reading;
        if (bigGoal != null) bigGoal.text = goalText;

        RefreshGuide();
    }

    private void AdjustMeasurement(float delta)
    {
        if (animating || reacting) return;
        if (!tubeHasSample || !sampleMeasured)
        {
            Log("Prvo napolni epruveta i povleci epruveta na vaga. Potoa koristi +/- na vagata.");
            return;
        }
        measuredGrams = Mathf.Clamp(Mathf.Round((measuredGrams + delta) * 10f) / 10f, .1f, 20f);
        UpdateScaleDisplay();
        UpdateSampleLevel();
        Log("Primerok: " + measuredGrams.ToString("0.0") + " g. Povleci vo casa.");
    }

    private void UpdateSampleLevel()
    {
        // Illustrative sample level, anchored at the bottom of the tube.
        float halfHeight = Mathf.Lerp(.02f, .42f, measuredGrams / 20f);
        tubeLiquidRenderer.transform.localScale = new Vector3(.17f, halfHeight, .17f);
        tubeLiquidRenderer.transform.localPosition = new Vector3(0f, -.34f + halfHeight, 0f);
    }

    private void Log(string message)
    {
        RefreshGuide();
        logText.text = "Rezultat: " + message;
    }

    private void Beep(float frequency, float duration)
    {
        audioSource.PlayOneShot(CreateTone(frequency, Mathf.Max(duration, .22f)), .75f);
    }

    private void StopReactionSound()
    {
        reactionAudioSource.Stop();
        if (reactionAudioSource.clip != null)
        {
            Destroy(reactionAudioSource.clip);
            reactionAudioSource.clip = null;
        }
    }

    private void PlayReactionSound(string sound)
    {
        StopReactionSound();
        if (sound != "chime" && sound != "low" && sound != "fizz") return;

        // Play once, with a smooth fade at both ends.
        const float duration = 3f;
        int sampleRate = 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float seconds = (float)i / sampleRate;
            float envelope = Mathf.Sin(Mathf.PI * seconds / duration);
            envelope *= envelope;
            if (sound == "fizz")
                data[i] = (Random.value * 2f - 1f) * .45f * envelope;
            else
            {
                float frequency = sound == "chime" ? 660f : 330f;
                float harmony = sound == "chime" ? 880f : 495f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * frequency * seconds)
                    + Mathf.Sin(2f * Mathf.PI * harmony * seconds)) * .25f * envelope;
            }
        }
        var clip = AudioClip.Create("reaction_" + sound, sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        reactionAudioSource.clip = clip;
        reactionAudioSource.Play();
    }

    private AudioClip CreateTone(float frequency, float duration)
    {
        int sampleRate = 44100;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        var data = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float envelope = 1f - ((float)i / sampleCount);
            data[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / sampleRate) * .55f * envelope;
        }
        var clip = AudioClip.Create("tone", sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

// All fixed UI regions fit their text locally, independent of camera or VR eye.
public class LabTextBounds : MonoBehaviour
{
    private TextMesh mesh;
    private Renderer textRenderer;
    private float width, height, originalSize;
    private bool wrap;
    private string lastRendered;

    public void Configure(float maxWidth, float maxHeight, bool wordWrap)
    {
        mesh = GetComponent<TextMesh>();
        textRenderer = GetComponent<Renderer>();
        originalSize = mesh.characterSize;
        width = maxWidth;
        height = maxHeight;
        wrap = wordWrap;
    }

    private static readonly int[] WrapWidths = { 18, 22, 26, 30, 34, 38, 42, 48, 56 };

    private static string WrapWords(string text, int limit)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + word.Length + 1 > limit)
            {
                lines.Add(line);
                line = "";
            }
            line += (line.Length == 0 ? "" : " ") + word;
        }
        if (line.Length > 0) lines.Add(line);
        return string.Join("\n", lines);
    }

    // Scale (<= 1) that makes the text at its original size fit inside the region.
    private float FitFactor()
    {
        Vector3 size = textRenderer.localBounds.size;
        return Mathf.Min(1f, width / Mathf.Max(.001f, size.x), height / Mathf.Max(.001f, size.y));
    }

    private void LateUpdate()
    {
        if (mesh == null || mesh.text == lastRendered) return;
        string text = mesh.text ?? "";
        if (wrap)
        {
            // Bound external reaction descriptions and errors as well as local messages.
            if (text.Length > 300) text = text.Substring(0, 297) + "...";
            string best = text;
            float bestFit = -1f;
            foreach (int limit in WrapWidths)
            {
                string candidate = WrapWords(text, limit);
                mesh.characterSize = originalSize;
                mesh.text = candidate;
                float f = FitFactor();
                // On ties prefer the wider wrap (fewer lines).
                if (f >= bestFit - .001f)
                {
                    bestFit = f;
                    best = candidate;
                }
            }
            text = best;
        }
        mesh.characterSize = originalSize;
        mesh.text = text;
        mesh.characterSize = originalSize * FitFactor();
        lastRendered = text;
    }
}

public class ClickableSubstance : MonoBehaviour
{
    public string Key;
    public VirtualLabBootstrap Lab;

    public void Activate()
    {
        Lab.SelectSubstance(Key);
    }
}

public class LabActionButton : MonoBehaviour
{
    public string Action;
    public VirtualLabBootstrap Lab;

    public void Activate()
    {
        Lab.RunAction(Action);
    }

    private void OnMouseDown()
    {
        Activate();
    }
}

public class VrGazeController : MonoBehaviour
{
    public bool IsVrEnabled { get; private set; }

    private const float EyeDistance = 0.064f;
    private const float GazeSeconds = 1.15f;
    // The starting camera is about ten units from the jars and action panel.
    private const float GazeDistance = 20f;
    private Camera leftCamera;
    private Camera rightCamera;
    private GameObject rig;
    private GameObject reticle;
    private Transform currentTarget;
    private float gazeTimer;
    private bool iconActivated;
    private Vector3 normalCameraPosition;
    private Quaternion normalCameraRotation;
    private Rect normalCameraRect;
    private bool gyroAvailable;
    private float mouseYaw;
    private float mousePitch;
    private bool headsetMode;
    private ControllerPointer[] controllerPointers;

    private sealed class ControllerPointer
    {
        public UnityEngine.InputSystem.InputAction Position;
        public UnityEngine.InputSystem.InputAction Rotation;
        public UnityEngine.InputSystem.InputAction Tracked;
        public UnityEngine.InputSystem.InputAction Trigger;
        public Renderer Line;
        public bool WasPressed;
        public bool WasTracked;
    }

    private ControllerPointer CreateControllerPointer(string hand)
    {
        string device = "<XRController>{" + hand + "}/";
        var pointer = new ControllerPointer
        {
            Position = new UnityEngine.InputSystem.InputAction(binding: device + "pointerPosition"),
            Rotation = new UnityEngine.InputSystem.InputAction(binding: device + "pointerRotation"),
            Tracked = new UnityEngine.InputSystem.InputAction(binding: device + "isTracked"),
            Trigger = new UnityEngine.InputSystem.InputAction(binding: device + "triggerPressed")
        };
        pointer.Position.Enable();
        pointer.Rotation.Enable();
        pointer.Tracked.Enable();
        pointer.Trigger.Enable();
        pointer.Line = VirtualLabBootstrap.CreateSegment(hand + " Selection Ray", new Material(Shader.Find("Sprites/Default")));
        pointer.Line.transform.SetParent(transform, false);
        pointer.Line.enabled = false;
        return pointer;
    }

    private bool UpdateControllerSelection()
    {
        var lab = GetComponent<VirtualLabBootstrap>();
        bool anyTracked = false;
        foreach (var pointer in controllerPointers)
        {
            bool tracked = pointer.Tracked.ReadValue<float>() > .5f;
            bool pressed = pointer.Trigger.ReadValue<float>() > .5f;
            pointer.Line.enabled = tracked;
            if (tracked)
            {
                anyTracked = true;
                Transform trackingSpace = leftCamera.transform.parent;
                Vector3 origin = trackingSpace.TransformPoint(pointer.Position.ReadValue<Vector3>());
                Vector3 direction = trackingSpace.rotation * pointer.Rotation.ReadValue<Quaternion>() * Vector3.forward;
                lab.Drag(pointer, new Ray(origin, direction), pointer.WasTracked && pressed && !pointer.WasPressed, pressed, true);
                Vector3 end = origin + direction * GazeDistance;
                Transform target = null;
                if (Physics.Raycast(origin, direction, out RaycastHit hit, GazeDistance))
                {
                    end = hit.point;
                    var substance = hit.collider.GetComponentInParent<ClickableSubstance>();
                    var button = hit.collider.GetComponentInParent<LabActionButton>();
                    if (substance != null) target = substance.transform;
                    else if (button != null) target = button.transform;
                }
                Color color = target != null ? Color.green : Color.cyan;
                pointer.Line.sharedMaterial.color = color;
                VirtualLabBootstrap.PositionSegment(pointer.Line, origin, end, .008f);
                // Reacquiring tracking while holding the trigger must not select.
                if (target != null && target.GetComponent<LabActionButton>() != null &&
                    pointer.WasTracked && pressed && !pointer.WasPressed)
                    ActivateTarget(target);
            }
            else lab.Drag(pointer, default, false, false, false);
            pointer.WasPressed = pressed;
            pointer.WasTracked = tracked;
        }
        return anyTracked;
    }

    private void OnDestroy()
    {
        if (controllerPointers == null) return;
        foreach (var pointer in controllerPointers)
        {
            pointer.Position.Dispose();
            pointer.Rotation.Dispose();
            pointer.Tracked.Dispose();
            pointer.Trigger.Dispose();
            if (pointer.Line != null) Destroy(pointer.Line.material);
        }
    }


    public void ConfigureHeadset(Camera cam)
        {
            headsetMode = true;
            leftCamera = cam;
            controllerPointers = new[] { CreateControllerPointer("LeftHand"), CreateControllerPointer("RightHand") };
            BuildReticle();
            IsVrEnabled = true;
            reticle.SetActive(true);
        }
    public void Configure(Camera sourceCamera)
    {
        leftCamera = sourceCamera;
        normalCameraPosition = sourceCamera.transform.position;
        normalCameraRotation = sourceCamera.transform.rotation;
        normalCameraRect = sourceCamera.rect;
        mouseYaw = normalCameraRotation.eulerAngles.y;
        mousePitch = normalCameraRotation.eulerAngles.x;
        gyroAvailable = SystemInfo.supportsGyroscope;
        if (gyroAvailable) Input.gyro.enabled = true;
        BuildRig();
        BuildReticle();
    }

    public void SetVrEnabled(bool enabled)
    {

        if (headsetMode) return;
        IsVrEnabled = enabled;
        if (rig == null || rightCamera == null) return;

        rig.SetActive(enabled);
        rightCamera.gameObject.SetActive(enabled);
        reticle.SetActive(enabled);

        if (enabled)
        {
            leftCamera.transform.SetParent(rig.transform, false);
            leftCamera.transform.localPosition = new Vector3(-EyeDistance * .5f, 0f, 0f);
            leftCamera.transform.localRotation = Quaternion.identity;
            leftCamera.rect = new Rect(0f, 0f, .5f, 1f);
            leftCamera.fieldOfView = 72f;
        }
        else
        {
            leftCamera.transform.SetParent(null);
            leftCamera.transform.position = normalCameraPosition;
            leftCamera.transform.rotation = normalCameraRotation;
            leftCamera.rect = normalCameraRect;
            leftCamera.fieldOfView = 60f;
            gazeTimer = 0f;
            currentTarget = null;
        }
    }

    private void Update()
    {
        if (!IsVrEnabled) return;
        if (headsetMode && UpdateControllerSelection())
        {
            reticle.SetActive(false);
            currentTarget = null;
            gazeTimer = 0f;
            return;
        }
        reticle.SetActive(true);
        if (!headsetMode) UpdateHeadRotation();
        UpdateGazeSelection();
    }
    private void BuildRig()
    {
        rig = new GameObject("Mobile 3D Box VR Rig");
        rig.transform.position = normalCameraPosition;
        rig.transform.rotation = normalCameraRotation;
        rig.SetActive(false);

        var rightObject = new GameObject("Right Eye Camera");
        rightObject.transform.SetParent(rig.transform, false);
        rightObject.transform.localPosition = new Vector3(EyeDistance * .5f, 0f, 0f);
        rightObject.transform.localRotation = Quaternion.identity;
        rightCamera = rightObject.AddComponent<Camera>();
        rightCamera.CopyFrom(leftCamera);
        rightCamera.rect = new Rect(.5f, 0f, .5f, 1f);
        rightCamera.tag = "Untagged";
        rightObject.SetActive(false);
    }

    private void BuildReticle()
    {
        reticle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        reticle.name = "VR Gaze Reticle";
        reticle.transform.localScale = Vector3.one * .035f;

        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        var renderer = reticle.GetComponent<Renderer>();
        if (shader != null)
        {
            renderer.material = new Material(shader);
            renderer.material.color = new Color(.04f, .85f, .78f, .85f);
        }

        Destroy(reticle.GetComponent<Collider>());
        reticle.SetActive(false);
    }

    private void UpdateHeadRotation()
    {
        if (gyroAvailable)
        {
            Quaternion attitude = Input.gyro.attitude;
            rig.transform.rotation = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(-attitude.x, -attitude.y, attitude.z, attitude.w);
        }
        else
        {
            mouseYaw += Input.GetAxis("Mouse X") * 2.2f;
            mousePitch -= Input.GetAxis("Mouse Y") * 2.2f;
            mousePitch = Mathf.Clamp(mousePitch, -55f, 55f);
            rig.transform.rotation = Quaternion.Euler(mousePitch, mouseYaw, 0f);
        }
    }

    private void UpdateGazeSelection()
    {
        Ray ray = new Ray(leftCamera.transform.position, leftCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, GazeDistance))
        {
            reticle.transform.position = hit.point - ray.direction * .035f;
            reticle.transform.rotation = Quaternion.LookRotation(ray.direction);
            Transform target = hit.collider.transform;
            bool tube = target.name == "Test Tube";
            bool beaker = target.name == "Beaker";
            bool selectable = tube || beaker || target.GetComponent<ClickableSubstance>() != null || target.GetComponent<LabActionButton>() != null;

            if (selectable)
            {
                if (currentTarget == target) gazeTimer += Time.deltaTime;
                else
                {
                    currentTarget = target;
                    iconActivated = false;
                    gazeTimer = 0f;
                }

                float scale = Mathf.Lerp(.035f, .07f, gazeTimer / GazeSeconds);
                reticle.transform.localScale = Vector3.one * scale;

                if (!iconActivated && gazeTimer >= GazeSeconds)
                {
                    if (tube) GetComponent<VirtualLabBootstrap>().GazeTube();
                    else if (beaker) GetComponent<VirtualLabBootstrap>().PourIntoFlask();
                    else
                    {
                        ActivateTarget(target);
                        var action = target.GetComponent<LabActionButton>()?.Action;
                        iconActivated = action == "sound" || action == "reset";
                    }
                    gazeTimer = 0f;
                }
                return;
            }
        }

        reticle.transform.position = leftCamera.transform.position + leftCamera.transform.forward * 2f;
        reticle.transform.rotation = Quaternion.LookRotation(leftCamera.transform.forward);
        reticle.transform.localScale = Vector3.one * .035f;
        currentTarget = null;
        gazeTimer = 0f;
    }

    private void ActivateTarget(Transform target)
    {
        var substance = target.GetComponent<ClickableSubstance>();
        if (substance != null) substance.Activate();

        var button = target.GetComponent<LabActionButton>();
        if (button != null) button.Activate();
    }
}
