using System.Collections;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Rebuilds the CPR_Office scene's room and dashboard UI. Safe to run again: it replaces what it built before.
// Menu: CPR > Build Office Room, CPR > Build Dashboard UI
public static class CPROfficeBuilder
{
    const string FontDir = "Assets/Fonts/";
    const string OfficePrefabs = "Assets/nappin/OfficeEssentialsPack/Prefabs/(Prb)";
    const string GenDir = "Assets/CPROffice";
    const float PropScale = 0.8f; // Office Pack props are ~25% oversized (desk 0.95 m, vending 2.4 m); 0.8 brings them to real sizes next to Joe
    const float WorldScale = 2.6f; // the existing rig and Joe are scaled ~2.5-2.8x, so the room is too

    // Pool-deck palette (CPRDashboardView repeats these values): deep-water navy, chalk figures,
    // rescue yellow only on what to do now, lifeguard red for the needle and for stopping.
    static readonly Color Ink = Hex("F4F7FA");       // chalk white
    static readonly Color Muted = Hex("9FC0DD");     // secondary text on navy (>= 7:1)
    static readonly Color Dim = Hex("6F93B5");       // scale numbers
    static readonly Color Good = Hex("3DD6A3");      // in target
    static readonly Color Warn = Hex("FF6B5E");      // off target
    static readonly Color Rescue = Hex("FFD23F");    // what to do now
    static readonly Color Lifeguard = Hex("E03A2F"); // needle, stop
    static readonly Color Water = Hex("4FA3E0");     // live depth
    static readonly Color Bezel = Hex("061528");     // screen frame and control strip
    static readonly Color ScreenBg = Hex("0B2A4A");  // deep water
    static readonly Color TileLine = new Color(0.27f, 0.47f, 0.68f, 0.18f); // pool-tile grout
    static readonly Color Card = Hex("071C33");      // wells sunk into the screen
    static readonly Color Line = Hex("1E4A75");      // tracks, buttons, steps still to come
    // Screen layout (canvas px, top-left origin): header, rope, body, footer row inside the screen; control strip below it.
    // Taller screen (was 700): step 4 gets a full-width wave row instead of squeezing everything into one band.
    const float W = 920, H = 860, Pad = 32, CW = W - 2 * Pad, ScreenH = 784, Top = 124, BodyH = 560, FootRow = 584, GroupH = 648, TrayY = 802;

    static TMP_FontAsset regular, semibold, bold;
    static Sprite rounded;

    // ------------------------------------------------------------------ room

    [MenuItem("CPR/Build Office Room")]
    public static void BuildRoom()
    {
        foreach (var n in new[] { "OfficeEnvironment", "OfficeOutside" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name.StartsWith("Cube")) go.SetActive(false);

        var root = new GameObject("OfficeEnvironment").transform;
        root.position = new Vector3(0f, 0f, -4f);
        root.localScale = Vector3.one * WorldScale;

        var wall = Mat("Wall", Hex("E6E1D8"), 0.1f);
        var ceiling = Mat("Ceiling", Hex("F3F1EC"), 0.05f);
        var trim = Mat("Trim", Hex("4A4D52"), 0.3f);
        var floor = Mat("Carpet", Hex("7E8287"), 0.05f);

        // Room shell, local metres: 8 x 8, 3 m high, player at the centre.
        Box(root, "Floor", new Vector3(0, -0.05f, 0), new Vector3(8, 0.1f, 8), floor);
        Box(root, "Ceiling", new Vector3(0, 3.05f, 0), new Vector3(8, 0.1f, 8), ceiling);
        Box(root, "Wall_Back", new Vector3(0, 1.5f, 4.05f), new Vector3(8.2f, 3, 0.1f), wall);
        BuildDoorWall(root, wall, trim);
        BuildWindowWall(root, wall);
        Box(root, "Wall_Right", new Vector3(4.05f, 1.5f, 0), new Vector3(0.1f, 3, 8.2f), wall);
        Box(root, "Skirting_Back", new Vector3(0, 0.05f, 3.99f), new Vector3(8, 0.1f, 0.02f), trim);
        Box(root, "Skirting_FrontA", new Vector3(-1.235f, 0.05f, -3.99f), new Vector3(5.53f, 0.1f, 0.02f), trim);
        Box(root, "Skirting_FrontB", new Vector3(3.335f, 0.05f, -3.99f), new Vector3(1.33f, 0.1f, 0.02f), trim);
        Box(root, "Skirting_Left", new Vector3(-3.99f, 0.05f, 0), new Vector3(0.02f, 0.1f, 8), trim);
        Box(root, "Skirting_Right", new Vector3(3.99f, 0.05f, 0), new Vector3(0.02f, 0.1f, 8), trim);

        // Furniture. Every Office Pack prefab faces +x at rotation 0, so: face +x = 0, -x = 180, +z = -90, -z = 90.
        // Work area under the windows (left wall). Desks stand 0.14 m off the wall so the window ledge clears the monitors.
        var desks = new System.Collections.Generic.List<GameObject>();
        foreach (var z in new[] { 1.9f, 0.36f })
        {
            var desk = Place(root, "Desk1", -3.45f, z, 0);
            OnTop(root, desk, "PC", -3.62f, z, 0);
            Place(root, "OfficeChair", -2.8f, z, 180);
            desks.Add(desk);
        }
        OnTop(root, desks[0], "DeskPlant", -3.6f, 2.45f, 0);
        OnTop(root, desks[1], "DeskLight", -3.55f, -0.15f, 0);
        var credenza = Place(root, "Drawer2", -3.6f, -1.55f, 0, 'L');
        OnTop(root, credenza, "Plant2", -3.62f, -1.75f, 0);
        Place(root, "Plant1", -3.6f, -3.45f, 0, 'L');

        // Back wall, behind the dashboard: bookcases on the left, a drinks corner on the right.
        FillShelf(root, Place(root, "Shelves1", -2.95f, 3.8f, 90, 'B'), 1);
        FillShelf(root, Place(root, "Shelves1", -1.75f, 3.8f, 90, 'B'), 2);
        Place(root, "Plant1", -0.85f, 3.7f, 0, 'B');
        Hang(root, "Clock", 0f, 2.35f, 3.9f, 90, false, 'B');
        Place(root, "TrashCan", 1.75f, 3.8f, 0, 'B');
        Place(root, "WaterDispenser", 2.25f, 3.8f, 90, 'B');
        Place(root, "VendingMachine", 3.35f, 3.5f, 90, 'B');

        // Lounge on the right: sofa against the wall, table, an armchair facing it, a rug and art above.
        Box(root, "Rug", new Vector3(2.65f, 0.004f, -0.6f), new Vector3(2.3f, 0.008f, 2.5f), Mat("Rug", Hex("3E5A5E"), 0f));
        Place(root, "Sofa2", 3.55f, -0.6f, 180, 'R');
        Place(root, "CoffeTable", 2.6f, -0.6f, 0);
        Place(root, "LoungeChair", 1.75f, -0.6f, 0);
        Place(root, "Plant2", 3.6f, -1.85f, 0, 'R');
        Place(root, "Plant2", 3.6f, 0.65f, 0, 'R');
        Art(root, new Vector3(3.985f, 1.75f, -0.6f));

        // Behind the player: kitchenette, AED, the door and the printer.
        var kitchen = Place(root, "KitchenModule", -1.8f, -3.6f, -90, 'F');
        PutOn(root, kitchen, "Microwave", -0.35f, -3.75f, -90, 1.2f);
        PutOn(root, kitchen, "CoffePot", -1.3f, -3.75f, -90, 1.2f);
        PutOn(root, kitchen, "Mug", -1.05f, -3.65f, 0, 1.2f);
        PutOn(root, kitchen, "Mug", -0.95f, -3.7f, 40, 1.2f);
        Place(root, "Printer", 3.35f, -3.5f, 180, 'F');

        // Pendant lights hung by the top of their cable; the cable passes through the ceiling.
        foreach (var p in new[] { new Vector2(-2, -2), new Vector2(2, -2), new Vector2(-2, 2), new Vector2(2, 2) })
            Hang(root, "CeilingLight1", p.x, 3.85f, p.y, 0, true);
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        // Indoor light: soft warm ambient + one key light angled like daylight through the windows.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("F4F2EE");
        RenderSettings.ambientEquatorColor = Hex("DAD6CF");
        RenderSettings.ambientGroundColor = Hex("ABA79F");
        var sun = GameObject.Find("Directional Light");
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(38f, 60f, 0f); // from the window side, so sunlight falls in through the glass
            var l = sun.GetComponent<Light>();
            l.color = Hex("FFF1DE");
            l.intensity = 1.4f;
            l.shadows = LightShadows.Soft;
        }
        BuildCity();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // Left wall with a 6.4 m ribbon of glass (sill 0.8 m, head 2.5 m) in three panes behind the desks.
    static void BuildWindowWall(Transform root, Material wall)
    {
        const float x = -4.05f, sill = 0.8f, head = 2.5f, half = 3.2f;
        float midY = (sill + head) / 2f, h = head - sill;
        Box(root, "Wall_Left_Low", new Vector3(x, sill / 2f, 0), new Vector3(0.1f, sill, 8.2f), wall);
        Box(root, "Wall_Left_High", new Vector3(x, (head + 3f) / 2f, 0), new Vector3(0.1f, 3f - head, 8.2f), wall);
        Box(root, "Wall_Left_PierBack", new Vector3(x, midY, (half + 4.1f) / 2f), new Vector3(0.1f, h, 4.1f - half), wall);
        Box(root, "Wall_Left_PierFront", new Vector3(x, midY, -(half + 4.1f) / 2f), new Vector3(0.1f, h, 4.1f - half), wall);

        var frame = Mat("WindowFrame", Hex("2B2E33"), 0.55f);
        var ledge = Mat("WindowLedge", Hex("F4F2EE"), 0.35f);
        var glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/nappin/OfficeEssentialsPack/Materials/(Mat)Glass.mat");
        const float f = 0.05f; // frame profile
        Box(root, "Window_Head", new Vector3(x, head - f / 2f, 0), new Vector3(0.12f, f, half * 2), frame);
        Box(root, "Window_Sill", new Vector3(x, sill + f / 2f, 0), new Vector3(0.12f, f, half * 2), frame);
        Box(root, "Window_Ledge", new Vector3(x + 0.12f, sill - 0.015f, 0), new Vector3(0.16f, 0.03f, half * 2 + 0.1f), ledge);
        foreach (var z in new[] { -half + f / 2f, -half / 3f, half / 3f, half - f / 2f })
            Box(root, "Window_Mullion", new Vector3(x, midY, z), new Vector3(0.12f, h, f), frame);
        Box(root, "Window_Glass", new Vector3(x, midY, 0), new Vector3(0.01f, h, half * 2), glass);
        var g = root.Find("Window_Glass").GetComponent<Renderer>();
        g.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(g.GetComponent<Collider>());
    }

    // Front wall with a 1 m door (x 1.6..2.6), its casing, lever handle and light switch, and an AED cabinet beside it.
    static void BuildDoorWall(Transform root, Material wall, Material trim)
    {
        const float z = -4.05f, l = 1.6f, r = 2.6f, top = 2.15f;
        Box(root, "Wall_FrontA", new Vector3((-4.1f + l) / 2f, 1.5f, z), new Vector3(l + 4.1f, 3, 0.1f), wall);
        Box(root, "Wall_FrontB", new Vector3((r + 4.1f) / 2f, 1.5f, z), new Vector3(4.1f - r, 3, 0.1f), wall);
        Box(root, "Wall_FrontLintel", new Vector3((l + r) / 2f, (top + 3f) / 2f, z), new Vector3(r - l, 3f - top, 0.1f), wall);

        var frame = Mat("WindowFrame", Hex("2B2E33"), 0.55f);
        var wood = Mat("DoorWood", Hex("8A5E40"), 0.35f);
        var metal = Mat("Metal", Hex("C9CCCF"), 0.85f);
        var white = Mat("Switch", Hex("F4F2EE"), 0.3f);
        Box(root, "Door_JambL", new Vector3(l - 0.035f, (top + 0.07f) / 2f, z), new Vector3(0.07f, top + 0.07f, 0.16f), frame);
        Box(root, "Door_JambR", new Vector3(r + 0.035f, (top + 0.07f) / 2f, z), new Vector3(0.07f, top + 0.07f, 0.16f), frame);
        Box(root, "Door_Head", new Vector3((l + r) / 2f, top + 0.035f, z), new Vector3(r - l + 0.14f, 0.07f, 0.16f), frame);
        Box(root, "Door_Slab", new Vector3((l + r) / 2f, (top - 0.01f) / 2f + 0.01f, z + 0.02f), new Vector3(r - l - 0.02f, top - 0.02f, 0.04f), wood);
        Box(root, "Door_Vision", new Vector3(r - 0.25f, 1.45f, z + 0.042f), new Vector3(0.12f, 0.9f, 0.006f), Mat("DoorGlass", Hex("3A4650"), 0.9f));
        Box(root, "Door_Rose", new Vector3(l + 0.12f, 1.0f, z + 0.045f), new Vector3(0.05f, 0.05f, 0.01f), metal);
        Box(root, "Door_Lever", new Vector3(l + 0.17f, 1.0f, z + 0.07f), new Vector3(0.13f, 0.022f, 0.022f), metal);
        Box(root, "LightSwitch", new Vector3(l - 0.25f, 1.2f, -3.995f), new Vector3(0.08f, 0.12f, 0.012f), white);

        // AED cabinet: green box, white front panel with a red heart mark.
        Box(root, "AED_Cabinet", new Vector3(0.95f, 1.35f, -3.93f), new Vector3(0.42f, 0.5f, 0.14f), Mat("AEDGreen", Hex("1E8A4C"), 0.4f));
        Box(root, "AED_Panel", new Vector3(0.95f, 1.32f, -3.858f), new Vector3(0.32f, 0.36f, 0.006f), white);
        Box(root, "AED_Mark", new Vector3(0.95f, 1.36f, -3.854f), new Vector3(0.12f, 0.12f, 0.006f), Mat("AEDRed", Hex("D23B32"), 0.3f));
        root.Find("AED_Mark").localRotation = Quaternion.Euler(0, 0, 45);
    }

    // Framed abstract print on the right wall.
    static void Art(Transform root, Vector3 c)
    {
        Box(root, "Art_Frame", c, new Vector3(0.03f, 0.82f, 1.42f), Mat("WindowFrame", Hex("2B2E33"), 0.55f));
        Box(root, "Art_Canvas", c + new Vector3(-0.017f, 0, 0), new Vector3(0.004f, 0.72f, 1.32f), Mat("ArtCanvas", Hex("EDE6DA"), 0.1f));
        Box(root, "Art_Block1", c + new Vector3(-0.02f, 0.06f, -0.3f), new Vector3(0.004f, 0.36f, 0.36f), Mat("ArtTerracotta", Hex("C8673E"), 0.1f));
        Box(root, "Art_Block2", c + new Vector3(-0.02f, -0.12f, 0.22f), new Vector3(0.004f, 0.2f, 0.55f), Mat("ArtTeal", Hex("2F5D62"), 0.1f));
        Box(root, "Art_Line", c + new Vector3(-0.02f, 0.2f, 0.25f), new Vector3(0.004f, 0.02f, 0.5f), Mat("WindowFrame", Hex("2B2E33"), 0.55f));
    }

    // What the window looks out on: an office on a high floor facing a skyline, with haze for depth.
    static void BuildCity()
    {
        var city = new GameObject("OfficeOutside").transform;
        var tints = new[] { Mat("City1", Hex("8C99A6"), 0.7f), Mat("City2", Hex("A9B2BA"), 0.5f), Mat("City3", Hex("6F7C89"), 0.8f), Mat("City4", Hex("C2BDB4"), 0.3f) };
        var ground = Mat("CityGround", Hex("7D8478"), 0f);
        Box(city, "Ground", new Vector3(-200f, -70f, 0f), new Vector3(400f, 1f, 600f), ground);
        var rnd = new System.Random(7);
        for (int i = 0; i < 70; i++)
        {
            float bx = -55f - (float)rnd.NextDouble() * 170f;
            float bz = -160f + (float)rnd.NextDouble() * 320f;
            float w = 12f + (float)rnd.NextDouble() * 22f, d = 12f + (float)rnd.NextDouble() * 22f;
            float top = -30f + (float)rnd.NextDouble() * (bx < -110f ? 110f : 60f); // taller towers further out
            float hgt = top + 70f;
            Box(city, "Building", new Vector3(bx, -70f + hgt / 2f, bz), new Vector3(w, hgt, d), tints[rnd.Next(tints.Length)]);
        }
        foreach (var r in city.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(r.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Hex("C8D3DE");
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 320f;
    }

    static Material Mat(string name, Color c, float smooth)
    {
        Directory.CreateDirectory(GenDir);
        string path = GenDir + "/M_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Box(Transform root, string name, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    // Centres the object's footprint on x,z; wall = 'B','F','L','R' pushes it flush against that wall.
    static GameObject Spawn(Transform root, string prefab, float x, float z, float rotY, char wall = ' ')
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(OfficePrefabs + prefab + ".prefab");
        if (p == null) { Debug.LogWarning("[CPROfficeBuilder] missing prefab " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, root);
        go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        go.transform.localScale *= PropScale;
        go.transform.localPosition = Vector3.zero;
        var b = WorldBounds(go);
        Vector3 target = root.TransformPoint(new Vector3(x, 0, z));
        Vector3 shift = new Vector3(target.x - b.center.x, 0, target.z - b.center.z);
        float inner = 4f * WorldScale - 0.03f * WorldScale;
        Vector3 c = root.position;
        if (wall == 'B') shift.z = c.z + inner - b.max.z;
        if (wall == 'F') shift.z = c.z - inner - b.min.z;
        if (wall == 'L') shift.x = c.x - inner - b.min.x;
        if (wall == 'R') shift.x = c.x + inner - b.max.x;
        go.transform.position += shift;
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Stands an object on the floor (or at a height, in local metres) at x,z.
    static GameObject Place(Transform root, string prefab, float x, float z, float rotY, char wall = ' ', float baseHeight = 0f)
    {
        var go = Spawn(root, prefab, x, z, rotY, wall);
        if (go == null) return null;
        float target = root.position.y + baseHeight * WorldScale;
        go.transform.position += Vector3.up * (target - WorldBounds(go).min.y);
        return go;
    }

    static void OnTop(Transform root, GameObject under, string prefab, float x, float z, float rotY)
    {
        if (under == null) return;
        var go = Spawn(root, prefab, x, z, rotY);
        if (go == null) return;
        go.transform.position += Vector3.up * (WorldBounds(under).max.y - WorldBounds(go).min.y);
    }

    // Local height of the first surface of `surface` below (x, fromY, z), or NaN. Uses temporary mesh colliders.
    static float HitY(Transform root, GameObject surface, float x, float z, float fromY)
    {
        var cols = new System.Collections.Generic.List<MeshCollider>();
        foreach (var mf in surface.GetComponentsInChildren<MeshFilter>()) cols.Add(mf.gameObject.AddComponent<MeshCollider>());
        var ray = new Ray(root.TransformPoint(new Vector3(x, fromY, z)), Vector3.down);
        float best = float.NegativeInfinity;
        foreach (var c in cols)
            if (c.Raycast(ray, out var hit, 100f)) best = Mathf.Max(best, hit.point.y);
        foreach (var c in cols) Object.DestroyImmediate(c);
        return float.IsNegativeInfinity(best) ? float.NaN : root.InverseTransformPoint(new Vector3(0, best, 0)).y;
    }

    static GameObject PutOn(Transform root, GameObject surface, string prefab, float x, float z, float rotY, float fromY)
    {
        float y = HitY(root, surface, x, z, fromY);
        if (surface == null || float.IsNaN(y)) return null;
        var go = Spawn(root, prefab, x, z, rotY);
        if (go != null) go.transform.position += Vector3.up * (root.TransformPoint(new Vector3(0, y, 0)).y - WorldBounds(go).min.y);
        return go;
    }

    // Rows of books on each board of a bookcase that stands against the back wall.
    static void FillShelf(Transform root, GameObject shelf, int seed)
    {
        if (shelf == null) return;
        var c = root.InverseTransformPoint(WorldBounds(shelf).center);
        var piles = new[] { "BookPile2", "BookPile3", "BookPile5", "BookPile4", "BookPile6", "BookPile7" };
        var rnd = new System.Random(seed);
        float from = 2.5f;
        for (int guard = 0; guard < 8; guard++)
        {
            float y = HitY(root, shelf, c.x, c.z, from);
            if (float.IsNaN(y) || y < 0.05f) break;
            foreach (var dx in new[] { -0.28f, 0.22f })
                if (rnd.NextDouble() < 0.8)
                {
                    var book = Spawn(root, piles[rnd.Next(piles.Length)], c.x + dx, c.z, 90);
                    if (book != null) book.transform.position += Vector3.up * (root.TransformPoint(new Vector3(0, y, 0)).y - WorldBounds(book).min.y);
                }
            from = y - 0.04f;
        }
    }

    // Hangs an object by its top from y (local metres): ceiling lights; or centres it at y for wall items.
    static void Hang(Transform root, string prefab, float x, float y, float z, float rotY, bool byTop = false, char wall = ' ')
    {
        var go = Spawn(root, prefab, x, z, rotY, wall);
        if (go == null) return;
        var b = WorldBounds(go);
        float target = root.position.y + y * WorldScale;
        go.transform.position += Vector3.up * (target - (byTop ? b.max.y : b.center.y));
    }

    // ------------------------------------------------------------------ dashboard UI

    [MenuItem("CPR/Build Dashboard UI")]
    public static void BuildUI()
    {
        regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-Regular SDF.asset");
        semibold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-SemiBold SDF.asset");
        bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-Bold SDF.asset");
        rounded = RoundedSprite();

        var canvas = GameObject.Find("DashboardWindow/Canvas").GetComponent<RectTransform>();
        var hud = (GameObject.Find("HUDWindow/World_HUD_Canvas") ?? GameObject.Find("HUDWindow/Camera_HUD_Canvas")).GetComponent<RectTransform>();
        var mgr = GameObject.Find("CPRManager");
        var view = canvas.GetComponent<CPRDashboardView>();
        if (view == null) view = canvas.gameObject.AddComponent<CPRDashboardView>();
        // By name: CPRLogicManager/CPRUIDisplay also exist in the CPRLogicCore test copy, so the type names are ambiguous here.
        var so = new SerializedObject(view);
        so.FindProperty("cpr").objectReferenceValue = mgr.GetComponent("CPRLogicManager");
        so.ApplyModifiedPropertiesWithoutUndo();
        // This link was lost in CPR_Office during the duplicate-GUID fix; without it the Next button does nothing.
        var scenario = new SerializedObject(mgr.GetComponent("CPRScenarioController"));
        scenario.FindProperty("cprManager").objectReferenceValue = mgr.GetComponent("CPRLogicManager");
        scenario.ApplyModifiedPropertiesWithoutUndo();

        // The original labels are replaced by CPRDashboardView in this scene.
        ((Behaviour)mgr.GetComponent("CPRUIDisplay")).enabled = false;
        var rx = mgr.GetComponent<ESP32Receiver>();
        rx.hudGraphRenderer = null; rx.hudDepthText = null; rx.hudBpmText = null;
        EditorUtility.SetDirty(rx);

        // Objects the original scripts reference live inside the groups after a first build: move them out first.
        foreach (var n in new[] { "Header/InfoButton", "Header/CalibrateButton", "Header/CaptureButton", "Header/RecordButton", "IntroGroup/Image", "IntroGroup/IllustrationWell/Image", "CompressionGroup/WaveCard/GraphPanel" })
        {
            var t = canvas.Find(n);
            if (t != null) t.SetParent(canvas, false);
        }
        var gp = canvas.Find("GraphPanel");
        if (gp != null) gp.SetParent(canvas.Find("SimulatorContainer"), false);
        foreach (var n in new[] { "PanelBG", "Divider", "Header", "IntroGroup", "CompressionGroup", "SummaryGroup", "Footer", "Seg1", "Seg2", "Seg3", "Seg4", "Seg5" })
        {
            var t = canvas.Find(n);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        canvas.sizeDelta = new Vector2(W, H);
        canvas.localScale = Vector3.one * 0.0045f; // ~1.6 x 1.2 m at real scale: a large wall screen, not a cinema
        canvas.parent.position = new Vector3(0f, 3.1f, 0f);

        foreach (var n in new[] { "InstructionText", "InstructionText (1)", "SummaryPanel/SummaryPanel (1)", "NextButton/NextButtonLabel",
                     "SimulatorContainer/DepthText", "SimulatorContainer/ScoreText", "SimulatorContainer/BpmText",
                     "SimulatorContainer/TimerText", "SimulatorContainer/CCFText", "SimulatorContainer/GraphBackground" })
        {
            var t = canvas.Find(n);
            if (t != null) t.gameObject.SetActive(false);
        }
        var summaryPanel = canvas.Find("SummaryPanel");
        summaryPanel.GetComponent<Image>().color = Color.clear;
        Stretch(summaryPanel as RectTransform);

        // A wall screen: deep-navy frame, the screen itself laid with a faint pool-tile grid, a control strip under it.
        var bg = Img("PanelBG", canvas, 0, 0, W, H, Bezel, 1.6f);
        bg.transform.SetAsFirstSibling();
        var screen = Img("Screen", bg.transform, 8, 8, W - 16, ScreenH, ScreenBg, 2f);
        var tiles = Img("PoolTiles", screen.transform, 0, 0, W - 16, ScreenH, TileLine, 1f);
        tiles.sprite = GenSprite("PoolTile", 64, 0, true, (x, y) => x < 2 || y < 2 ? 1f : 0f);
        tiles.type = Image.Type.Tiled; tiles.pixelsPerUnitMultiplier = 1.6f; // 40 px tiles
        screen.raycastTarget = bg.raycastTarget = false;

        // ---- Header: step title, timer, tools; step segments underneath
        var header = Rect("Header", canvas, Pad, 24, CW, 56);
        view.stepTitle = Txt("StepTitle", header, 0, 0, 340, 56, "", 30, semibold, Ink, TextAlignmentOptions.MidlineLeft);
        view.stepTitle.textWrappingMode = TextWrappingModes.NoWrap;

        var timer = Rect("TimerGroup", header, 356, 0, 180, 56);
        view.timerGroup = timer.gameObject;
        Txt("Left", timer, 0, 0, 60, 56, "เหลือ", 20, regular, Muted, TextAlignmentOptions.MidlineLeft); // time left, not elapsed
        view.timerText = Txt("Time", timer, 62, 0, 110, 56, "02:00", 38, bold, Ink, TextAlignmentOptions.MidlineLeft);
        view.timerText.textWrappingMode = TextWrappingModes.NoWrap;

        // The friend's tool buttons keep their objects (CPRScenarioController holds references to them).
        float tx = CW;
        foreach (var spec in new[] { "InfoButton:52", "RecordButton:52", "CaptureButton:52", "CalibrateButton:112" })
        {
            string n = spec.Split(':')[0]; float bw = float.Parse(spec.Split(':')[1]);
            var b = canvas.Find(n) as RectTransform;
            if (b == null) continue;
            tx -= bw;
            b.SetParent(header, false);
            TopLeft(b, tx, 2, bw, 52);
            tx -= 10;
            var bimg = b.GetComponent<Image>();
            bimg.sprite = rounded; bimg.type = Image.Type.Sliced; bimg.pixelsPerUnitMultiplier = 1.3f;
            bimg.color = Line;
            var lbl = b.Find("Label")?.GetComponent<TextMeshProUGUI>() ?? b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null) { Stretch(lbl.rectTransform); lbl.alignment = TextAlignmentOptions.Center; }
            if (n == "InfoButton") { Restyle(lbl, "", 26, bold, Ink); IconChild(b, "InfoIcon", InfoIcon()); }
            else if (lbl != null) { Restyle(lbl, null, 19, semibold, Ink); lbl.enableAutoSizing = false; }
            foreach (var icon in b.GetComponentsInChildren<Image>(true))
                if (icon.transform != b) (icon.transform as RectTransform).sizeDelta = new Vector2(26, 26);
        }

        view.stepChips = new Image[5];
        view.stepLabels = new TextMeshProUGUI[0];
        float segW = (CW - 4 * 8) / 5f;
        for (int i = 0; i < 5; i++)
        {
            view.stepChips[i] = Img("Seg" + (i + 1), canvas, Pad + i * (segW + 8), 94, segW, 8, Line, 4f); // plain solid step segments
        }

        // ---- Steps 1-3: illustration + one instruction that owns the screen
        var intro = Rect("IntroGroup", canvas, Pad, Top, CW, GroupH);
        view.introGroup = intro.gameObject;
        // Illustrations are 4:3; the well hugs the picture and sits centred in the body with the text.
        const float illusH = 24 + 352 * 0.75f + 24, introY = (BodyH - 24 - illusH) / 2f;
        var illusWell = Img("IllustrationWell", intro, 0, introY, 400, illusH, Card, 1.6f);
        var illus = canvas.Find("Image");
        illus.SetParent(illusWell.transform, false);
        TopLeft(illus as RectTransform, 24, 24, 352, 352 * 0.75f);
        illus.GetComponent<Image>().preserveAspect = true;
        // Headline + numbered actions; every line is one whole phrase, so nothing wraps mid-thought.
        view.instructionText = Txt("Instruction", intro, 440, introY, CW - 440, illusH, "", 32, semibold, Ink, TextAlignmentOptions.MidlineLeft);
        view.instructionText.lineSpacing = 22;
        var hintCard = Img("HintCard", intro, 0, FootRow, CW - 226, 64, Card, 1.6f);
        Txt("Hint", hintCard.transform, 24, 0, CW - 274, 64, "มองปุ่ม ถัดไป ค้างไว้ 1 วินาที หรือชี้มือแล้วจีบนิ้ว เพื่อไปขั้นต่อไป", 21, regular, Muted, TextAlignmentOptions.MidlineLeft);

        // ---- Step 4: pace-clock dial (rate + time), depth marker, recoil/CCF, wave, cue bar
        var comp = Rect("CompressionGroup", canvas, Pad, Top, CW, GroupH);
        view.compressionGroup = comp.gameObject;
        // Row 1: pace clock | depth marker | recoil + CCF.  Row 2: the wave across the full width.
        const float row1 = 384, waveY = row1 + 16, waveH = BodyH - waveY;
        BuildPaceClock(comp, view, 0, 0, row1);
        BuildDepthMarker(comp, view, 408, 0, 170, row1);
        float colX = 602, rw = CW - colX, tileH = (row1 - 16) / 2f;
        view.recoilTile = TileUI(comp, colX, 0, rw, tileH, "ปล่อยคืนสุด", "%");
        view.ccfTile = TileUI(comp, colX, tileH + 16, rw, tileH, "กดต่อเนื่อง (CCF)", "%");
        var card = Img("WaveCard", comp, 0, waveY, CW, waveH, Card, 1.6f);
        Txt("Title", card.transform, 24, 10, CW - 48, 28, "คลื่นการกด · 0–7 ซม.", 19, regular, Muted, TextAlignmentOptions.MidlineLeft);
        var graph = canvas.Find("SimulatorContainer/GraphPanel");
        graph.SetParent(card.transform, false);
        TopLeft(graph as RectTransform, 20, 44, CW - 40, waveH - 58);
        var g = graph.GetComponent<UIGraphRenderer>();
        g.lineColor = Ink; g.lineThickness = 3f;
        g.targetZoneColor = new Color(Good.r, Good.g, Good.b, 0.25f);
        g.targetLineColor = new Color(Good.r, Good.g, Good.b, 0.7f);
        g.dangerLineColor = new Color(Warn.r, Warn.g, Warn.b, 0.7f);
        g.baselineColor = new Color(Ink.r, Ink.g, Ink.b, 0.2f);
        EditorUtility.SetDirty(g);

        // Yellow carries only the instruction; the running score sits in its own well beside it.
        const float cueW = CW - 226 - 136;
        view.cueBar = Img("CueBar", comp, 0, FootRow, cueW, 64, Rescue, 1.6f);
        view.feedbackText = Txt("Feedback", view.cueBar.transform, 24, 0, cueW - 40, 64, "", 28, bold, ScreenBg, TextAlignmentOptions.MidlineLeft);
        view.feedbackText.textWrappingMode = TextWrappingModes.NoWrap;
        var scoreWell = Img("ScoreWell", comp, cueW + 12, FootRow, 124, 64, Card, 1.6f);
        Txt("Label", scoreWell.transform, 16, 4, 92, 22, "คะแนน", 16, regular, Muted, TextAlignmentOptions.TopLeft);
        view.scoreText = Txt("Score", scoreWell.transform, 16, 22, 92, 40, "0", 34, bold, Ink, TextAlignmentOptions.MidlineLeft);
        view.scoreText.textWrappingMode = TextWrappingModes.NoWrap;

        // ---- Step 5: summary on the same instruments: score on the pace-clock face, results on one ruled board
        var sum = Rect("SummaryGroup", canvas, Pad, Top, CW, GroupH);
        view.summaryGroup = sum.gameObject;
        var disc = GenSprite("Disc", 256, 0, false, (px, py) => Annulus(px, py, 256, 0f));
        var rim = GenSprite("RingThin", 256, 0, false, (px, py) => Annulus(px, py, 256, 0.93f));
        const float sd = 460;
        var face = Img("ScoreClock", sum, 0, (BodyH - sd) / 2f, sd, sd, Card, 1f);
        face.sprite = disc; face.type = Image.Type.Simple;
        Ring(face.transform, "RimTrack", sd, rim, Line, 1f, 0f);
        view.sumScoreRing = Ring(face.transform, "ScoreRim", sd, rim, Good, 0f, 0f);
        var sl = Txt("Label", face.transform, 0, 0, 240, 30, "คะแนนรวม", 22, regular, Muted, TextAlignmentOptions.Center);
        Center(sl.rectTransform, new Vector2(0, 110));
        view.sumScore = Txt("Score", face.transform, 0, 0, 300, 170, "0", 160, bold, Ink, TextAlignmentOptions.Center);
        Center(view.sumScore.rectTransform, new Vector2(0, 0));
        var of = Txt("Of", face.transform, 0, 0, 240, 30, "จาก 100", 22, regular, Muted, TextAlignmentOptions.Center);
        Center(of.rectTransform, new Vector2(0, -104));

        var verdictWell = Img("VerdictWell", sum, 0, FootRow, CW - 226, 64, Card, 1.6f);
        view.sumVerdict = Txt("Verdict", verdictWell.transform, 24, 0, CW - 274, 64, "", 30, bold, Good, TextAlignmentOptions.MidlineLeft);
        view.sumVerdict.textWrappingMode = TextWrappingModes.NoWrap;

        const float bx = 488, bw2 = CW - bx;
        var board = Img("ResultsBoard", sum, bx, 0, bw2, BodyH, Card, 1.6f).transform;
        string[] labels = { "ความลึกถูกต้อง", "จังหวะถูกต้อง", "ปล่อยคืนสุด", "กดต่อเนื่อง (CCF)", "จำนวนครั้งที่กด", "หยุดกดเกิน 2 วินาที", "เวลาที่ใช้" };
        var vals = new TextMeshProUGUI[7];
        view.sumBars = new Image[4];
        var solid = SolidSprite();
        const float top0 = 20, rowH = (BodyH - 2 * top0) / 7f;
        for (int i = 0; i < 7; i++)
        {
            float ry = top0 + i * rowH;
            if (i > 0) Img("Rule" + i, board, 24, ry, bw2 - 48, 2, Line, 4f).sprite = solid;
            // label over a full-width bar on the left, value on the right
            bool bar = i < 4;
            Txt("Label" + i, board, 24, ry + (bar ? 8 : 0), bw2 - 180, bar ? 34 : rowH, labels[i], 20, regular, Muted, TextAlignmentOptions.MidlineLeft);
            vals[i] = Txt("Value" + i, board, bw2 - 154, ry, 130, rowH, "–", 32, bold, Ink, TextAlignmentOptions.MidlineRight);
            vals[i].textWrappingMode = TextWrappingModes.NoWrap;
            if (!bar) continue;
            const float barW = bw2 - 48 - 150;
            var track = Img("Track" + i, board, 24, ry + 48, barW, 10, Line, 8f);
            var fill = Img("Bar" + i, track.transform, 0, 0, barW, 10, Good, 8f);
            fill.sprite = solid; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f;
            view.sumBars[i] = fill;
            // 80 % target tick on every bar
            Img("Target", track.transform, barW * 0.8f - 1, -4, 3, 18, Ink, 8f).sprite = solid;
        }
        view.sumDepth = vals[0]; view.sumRate = vals[1]; view.sumRecoil = vals[2]; view.sumCcf = vals[3];
        view.sumCount = vals[4]; view.sumPauses = vals[5]; view.sumTime = vals[6];

        // ---- Control strip under the screen: tester tools (step 4 only)
        var sim = canvas.Find("SimulatorContainer") as RectTransform;
        Stretch(sim);
        var testLabel = sim.Find("TestLabel");
        if (testLabel != null) Object.DestroyImmediate(testLabel.gameObject);
        view.testerTools = sim.gameObject;
        Txt("TestLabel", sim, Pad, TrayY, 64, 48, "ทดสอบ", 17, regular, Muted, TextAlignmentOptions.MidlineLeft);
        string[] simButtons = { "StartSimButton", "AutoDemoButton", "MockToggleButton" };
        for (int i = 0; i < 3; i++)
        {
            var b = sim.Find(simButtons[i]) as RectTransform;
            TopLeft(b, Pad + 70 + i * 168, TrayY + 2, 156, 44);
            var im = b.GetComponent<Image>();
            im.sprite = rounded; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 1.3f; im.color = Line;
            var l = b.GetComponentInChildren<TextMeshProUGUI>(true);
            Stretch(l.rectTransform); l.alignment = TextAlignmentOptions.Center;
            Restyle(l, null, 15, regular, Ink);
            l.enableAutoSizing = false;
        }
        var slider = sim.Find("DepthSlider") as RectTransform;
        TopLeft(slider, Pad + 70 + 3 * 168 + 12, TrayY + 14, 180, 20);
        foreach (var im in slider.GetComponentsInChildren<Image>(true))
            im.color = im.name == "Background" ? Line : im.name == "Fill" ? Water : Ink;

        var next = canvas.Find("NextButton") as RectTransform;
        TopLeft(next, W - Pad - 210, Top + FootRow, 210, 64);
        var nimg = next.GetComponent<Image>();
        nimg.sprite = rounded; nimg.type = Image.Type.Sliced; nimg.pixelsPerUnitMultiplier = 1.1f; nimg.color = Ink;
        view.nextButton = nimg;
        var nl = next.Find("Label");
        if (nl != null) Object.DestroyImmediate(nl.gameObject);
        view.nextLabel = Txt("Label", next, 0, 0, 210, 64, "ถัดไป", 26, bold, ScreenBg, TextAlignmentOptions.Center);
        next.SetAsLastSibling();

        // ---- Criteria page (i): full-screen card above everything
        var modal = canvas.Find("SummaryPanel/InfoModalPanel") ?? canvas.Find("InfoModalPanel");
        modal.SetParent(canvas, false);
        Stretch(modal as RectTransform);
        var mimg = modal.GetComponent<Image>();
        mimg.sprite = rounded; mimg.type = Image.Type.Sliced; mimg.pixelsPerUnitMultiplier = 1.6f; mimg.color = ScreenBg;
        var itext = modal.Find("InfoText") as RectTransform;
        TopLeft(itext, 48, 40, W - 140, H - 80);
        var itmp = itext.GetComponent<TextMeshProUGUI>();
        Restyle(itmp, null, 24, regular, Ink);
        itmp.lineSpacing = 4;
        itmp.enableAutoSizing = true; itmp.fontSizeMin = 18; itmp.fontSizeMax = 26;
        var close = modal.Find("CloseInfoButton") as RectTransform;
        TopLeft(close, W - 84, 28, 56, 56);
        close.GetComponent<Image>().sprite = rounded; close.GetComponent<Image>().type = Image.Type.Sliced;
        close.GetComponent<Image>().pixelsPerUnitMultiplier = 0.7f; close.GetComponent<Image>().color = Card;
        Restyle(close.GetComponentInChildren<TextMeshProUGUI>(true), "", 24, bold, Ink);
        IconChild(close, "CloseIcon", CloseIcon());
        modal.SetAsLastSibling();

        // In the editor show only steps 1-3; CPRDashboardView switches groups while playing.
        comp.gameObject.SetActive(false);
        sum.gameObject.SetActive(false);

        BuildHud(hud, view);
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("CPR/Integrate VR Features into CPR_Office")]
    public static void IntegrateVRFeaturesIntoOfficeScene()
    {
        const string officeScenePath = "Assets/Scenes/CPR_Office.unity";
        const string sampleScenePath = "Assets/Scenes/SampleScene.unity";

        var scene = EditorSceneManager.OpenScene(officeScenePath, OpenSceneMode.Single);
        regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-Regular SDF.asset");
        semibold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-SemiBold SDF.asset");
        bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "IBMPlexSansThai-Bold SDF.asset");
        rounded = RoundedSprite();

        // 1. Lock DashboardWindow & HUDWindow in place so accidental grabs cannot drag UI into the floor
        var dashboardWindow = GameObject.Find("DashboardWindow");
        if (dashboardWindow != null)
        {
            dashboardWindow.transform.position = new Vector3(0f, 3.1f, 0f);
            dashboardWindow.transform.rotation = Quaternion.identity;
            LockFloatingWindow(dashboardWindow, 2.2f);
        }

        var hudWindow = GameObject.Find("HUDWindow");
        if (hudWindow != null)
        {
            var oldWorldHud = hudWindow.transform.Find("Camera_HUD_Canvas");
            if (oldWorldHud != null)
                oldWorldHud.name = "World_HUD_Canvas";

            var mainCamForHud = GameObject.Find("XR Origin (VR)/Camera Offset/Main Camera");
            hudWindow.transform.position = new Vector3(-2.1f, 1.5f, -2.2f);
            if (mainCamForHud != null)
            {
                Vector3 dir = hudWindow.transform.position - mainCamForHud.transform.position;
                if (dir.sqrMagnitude > 0.001f)
                    hudWindow.transform.rotation = Quaternion.LookRotation(dir);
            }
            LockFloatingWindow(hudWindow, 1.1f);
        }

        var canvasGo = GameObject.Find("DashboardWindow/Canvas");
        var mgr = GameObject.Find("CPRManager");
        var xrOriginGo = GameObject.Find("XR Origin (VR)");
        var mainCamGo = GameObject.Find("XR Origin (VR)/Camera Offset/Main Camera");
        if (canvasGo == null || mgr == null || xrOriginGo == null || mainCamGo == null)
        {
            Debug.LogError("[CPROfficeBuilder] Missing required objects in CPR_Office.unity.");
            return;
        }

        var canvas = canvasGo.GetComponent<RectTransform>();
        var mainCam = mainCamGo.GetComponent<Camera>();
        var cprLogic = mgr.GetComponent<CPRLogicManager>();
        var scenario = mgr.GetComponent<CPRScenarioController>();
        var receiver = mgr.GetComponent<ESP32Receiver>();
        var tb = mgr.GetComponent<ThingsBoardBridge>();
        var uiDisplay = mgr.GetComponent<CPRUIDisplay>();

        // 2. Ensure CPRLogicManager uses audited defaults (0 initial score, 5-6 cm depth, 0.15 peak threshold)
        if (cprLogic != null)
        {
            cprLogic.score = 0f;
            cprLogic.peakThreshold = 0.15f;
            cprLogic.recoilThreshold = 0.08f;
            cprLogic.goodDepthMin = 5f / 7f;
            cprLogic.goodDepthMax = 6f / 7f;
            cprLogic.targetBpmMin = 100f;
            cprLogic.targetBpmMax = 120f;
            EditorUtility.SetDirty(cprLogic);
        }

        if (uiDisplay != null)
        {
            uiDisplay.enabled = false;
            EditorUtility.SetDirty(uiDisplay);
        }

        if (tb != null)
        {
            var tbSo = new SerializedObject(tb);
            var urlProp = tbSo.FindProperty("serverUrl");
            if (urlProp != null) urlProp.stringValue = "";
            tbSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tb);
        }

        // 3. Upgrade Dashboard Header with Calibrate ("ตั้งศูนย์"), Capture (camera icon), and Record (video/stop icon)
        var header = canvas.Find("Header") as RectTransform;
        if (header != null)
        {
            var timerGroup = header.Find("TimerGroup") as RectTransform;
            if (timerGroup != null)
                TopLeft(timerGroup, 466, 0, 156, 48);

            var infoBtnTr = header.Find("InfoButton") as RectTransform;
            if (infoBtnTr != null)
                TopLeft(infoBtnTr, 820, 2, 44, 44);

            foreach (var oldName in new[] { "CalibrateButton", "CaptureButton", "RecordButton" })
            {
                var existing = header.Find(oldName);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
            }

            var calBtn = CreateHeaderTextButton(header, "CalibrateButton", 630, 2, 84, 44, "ตั้งศูนย์",
                new Color(1f, 1f, 1f, 0.10f), out var calLabel);
            var capSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/textures/UI/Icon_Capture.png");
            var vidSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/textures/UI/Icon_Video.png");
            var stopSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/textures/UI/Icon_Stop.png");

            var capBtn = CreateHeaderIconButton(header, "CaptureButton", 720, 2, 44, 44,
                new Color(0.169f, 0.169f, 0.169f, 1f), capSprite, "CaptureIcon", out _, out var capIcon);
            var recBtn = CreateHeaderIconButton(header, "RecordButton", 770, 2, 44, 44,
                new Color(0.169f, 0.169f, 0.169f, 1f), vidSprite, "RecordIcon", out var recBg, out var recIcon);

            // Update intro hint to mention both Gaze 1s and Hand Tracking Pinch
            var hintTr = canvas.Find("IntroGroup/Hint");
            if (hintTr != null)
            {
                var hintTmp = hintTr.GetComponent<TextMeshProUGUI>();
                if (hintTmp != null)
                {
                    hintTmp.text = "มองปุ่ม ถัดไป ค้างไว้ 1 วินาที หรือชี้มือแล้วจีบนิ้ว เพื่อไปขั้นต่อไป";
                    EnableThaiMarks(hintTmp);
                    EditorUtility.SetDirty(hintTmp);
                }
            }

            // Ensure InfoModal uses Thai-friendly font & mark positioning
            var infoModalTr = canvas.Find("InfoModalPanel");
            if (infoModalTr != null)
            {
                var infoTmp = infoModalTr.Find("InfoText")?.GetComponent<TextMeshProUGUI>();
                if (infoTmp != null)
                {
                    Restyle(infoTmp, null, 20, regular, Ink);
                    infoTmp.lineSpacing = 8f;
                }
                infoModalTr.SetAsLastSibling();
            }

            // 4. Add & wire Main Camera components: VRGazeClicker, VRScreenshotCapture, VRVideoRecorder
            var gaze = mainCamGo.GetComponent<VRGazeClicker>();
            if (gaze == null) gaze = mainCamGo.AddComponent<VRGazeClicker>();
            gaze.dwellTime = 1.0f;
            gaze.minGazeDistance = 0.5f;
            gaze.maxGazeDistance = 30.0f;
            gaze.defaultReticleDistance = 3.6f;
            gaze.hideReticleBelowBoard = true;
            gaze.preferredCanvasRoot = canvas;
            gaze.boardBottomMarginWorld = 0.25f;
            gaze.downwardPitchThresholdY = -0.26f;
            var reticle = mainCamGo.transform.Find("GazeReticle");
            if (reticle != null) gaze.reticleRenderer = reticle.GetComponent<Renderer>();
            EditorUtility.SetDirty(gaze);

            var screenshot = mainCamGo.GetComponent<VRScreenshotCapture>();
            if (screenshot == null) screenshot = mainCamGo.AddComponent<VRScreenshotCapture>();
            screenshot.sourceCamera = mainCam;
            screenshot.captureWidth = 1920;
            screenshot.captureHeight = 1080;
            screenshot.captureCooldown = 1.0f;
            screenshot.gallerySubfolder = "VR_CPR";
            screenshot.toastDuration = 2.4f;
            EditorUtility.SetDirty(screenshot);

            var recorder = mainCamGo.GetComponent<VRVideoRecorder>();
            if (recorder == null) recorder = mainCamGo.AddComponent<VRVideoRecorder>();
            recorder.sourceCamera = mainCam;
            recorder.recordWidth = 1280;
            recorder.recordHeight = 720;
            recorder.targetFps = 24;
            recorder.videoBitRate = 4000000;
            recorder.maxDurationSeconds = 300f;
            recorder.gallerySubfolder = "VR_CPR";
            EditorUtility.SetDirty(recorder);

            // 5. Add & wire VRHandTrackingController + VRControllerVisualSync (PICO 4 3D controller models) on XR Origin (VR)
            var handCtrl = xrOriginGo.GetComponent<VRHandTrackingController>();
            if (handCtrl == null) handCtrl = xrOriginGo.AddComponent<VRHandTrackingController>();
            handCtrl.xrOrigin = xrOriginGo.GetComponent<Unity.XR.CoreUtils.XROrigin>();
            handCtrl.headCamera = mainCam;
            handCtrl.preferredCanvasRoot = canvas;
            handCtrl.minRayDistance = 0.25f;
            handCtrl.maxRayDistance = 20.0f;
            handCtrl.dwellTime = 1.0f;
            handCtrl.clickCooldown = 0.4f;
            handCtrl.pinchDistanceThresholdMeters = 0.026f;
            handCtrl.raySmoothing = 18.0f;
            handCtrl.hideRayBelowScreen = true;
            handCtrl.downwardHandDirectionY = -0.22f;
            handCtrl.boardBottomMarginWorld = 0.25f;
            handCtrl.headDownwardThresholdY = -0.26f;
            EditorUtility.SetDirty(handCtrl);

            var camOffset = xrOriginGo.transform.Find("Camera Offset");
            if (camOffset != null)
            {
                // Disable competing XRI Near-Far interactors that had no controller model and dragged UI panels
                foreach (var interactorName in new[] { "Left Hand Interaction", "Right Hand Interaction" })
                {
                    var oldInteractor = camOffset.Find(interactorName);
                    if (oldInteractor != null)
                        oldInteractor.gameObject.SetActive(false);
                }

                var leftCtrlVis = EnsurePicoControllerVisual(camOffset, "LeftControllerVisual",
                    "Packages/com.unity.xr.openxr.picoxr/Assets/Resources/Controller/PICO 4 L.prefab");
                var rightCtrlVis = EnsurePicoControllerVisual(camOffset, "RightControllerVisual",
                    "Packages/com.unity.xr.openxr.picoxr/Assets/Resources/Controller/PICO 4 R.prefab");

                var ctrlSync = xrOriginGo.GetComponent<VRControllerVisualSync>();
                if (ctrlSync == null) ctrlSync = xrOriginGo.AddComponent<VRControllerVisualSync>();
                ctrlSync.xrOrigin = xrOriginGo.GetComponent<Unity.XR.CoreUtils.XROrigin>();
                ctrlSync.headCamera = mainCam;
                ctrlSync.preferredCanvasRoot = canvas;
                ctrlSync.leftControllerVisual = leftCtrlVis;
                ctrlSync.rightControllerVisual = rightCtrlVis;
                ctrlSync.hideRayBelowScreen = true;
                ctrlSync.downwardDirectionY = -0.22f;
                ctrlSync.boardBottomMarginWorld = 0.25f;
                ctrlSync.headDownwardThresholdY = -0.26f;
                EditorUtility.SetDirty(ctrlSync);
            }

            // 6. Camera-attached canvas for the screenshot toast and REC badge (no mini-HUD)
            BuildCameraHudCanvas(mainCamGo.transform);

            // 7. Wire ESP32Receiver (both Dashboard graph and Camera HUD + 1.6x physical manikin depth scaling)
            if (receiver != null)
            {
                receiver.cprManager = cprLogic;
                receiver.mainGraphRenderer = canvas.Find("CompressionGroup/WaveCard/GraphPanel")?.GetComponent<UIGraphRenderer>();
                receiver.hudGraphRenderer = null;
                receiver.hudDepthText = null;
                receiver.hudBpmText = null;
                receiver.listenPort = 8055;
                receiver.depthScaleMultiplier = 1.6f;
                EditorUtility.SetDirty(receiver);
            }

            // 8. Wire CPRScenarioController to all buttons & capture/record tools
            if (scenario != null)
            {
                scenario.cprManager = cprLogic;
                scenario.espReceiver = receiver;
                scenario.calibrateButton = calBtn;
                scenario.calibrateButtonLabel = calLabel;
                scenario.screenshotCapture = screenshot;
                scenario.captureButton = capBtn;
                scenario.captureIconImage = capIcon;
                scenario.captureButtonLabel = null;
                scenario.videoRecorder = recorder;
                scenario.recordButton = recBtn;
                scenario.recordButtonBackground = recBg;
                scenario.recordIconImage = recIcon;
                scenario.recordIdleSprite = vidSprite;
                scenario.recordActiveSprite = stopSprite;
                if (infoBtnTr != null) scenario.infoButton = infoBtnTr.GetComponent<Button>();
                if (infoModalTr != null)
                {
                    scenario.infoModalPanel = infoModalTr.gameObject;
                    scenario.closeInfoButton = infoModalTr.Find("CloseInfoButton")?.GetComponent<Button>();
                    scenario.infoText = infoModalTr.Find("InfoText")?.GetComponent<TextMeshProUGUI>();
                }
                EditorUtility.SetDirty(scenario);
            }
        }

        // 9. Ensure ONLY CPR_Office is enabled in Build Settings (SampleScene kept disabled as fallback)
        var buildScenes = new System.Collections.Generic.List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(officeScenePath, true)
        };
        if (File.Exists(sampleScenePath))
            buildScenes.Add(new EditorBuildSettingsScene(sampleScenePath, false));
        EditorBuildSettings.scenes = buildScenes.ToArray();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[CPROfficeBuilder] Integrated VR Hand Tracking, PICO 4 Controllers, stereo-aligned GazeReticle, locked UI windows, Camera HUD, Capture/Record, Calibrate, and 1.6x depth scaling into CPR_Office.unity.");
    }

    static void LockFloatingWindow(GameObject windowGo, float minY)
    {
        if (windowGo == null) return;

        var grabbable = windowGo.GetComponent<GrabbableWindow>();
        if (grabbable != null)
        {
            grabbable.minHeightY = minY;
            grabbable.enabled = false;
            EditorUtility.SetDirty(grabbable);
        }

        var grabInteractable = windowGo.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (grabInteractable != null)
        {
            grabInteractable.enabled = false;
            EditorUtility.SetDirty(grabInteractable);
        }

        var rb = windowGo.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.useGravity = false;
            rb.isKinematic = true;
            EditorUtility.SetDirty(rb);
        }

        foreach (Transform child in windowGo.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "GrabBar")
                child.gameObject.SetActive(false);
        }
    }

    static GameObject EnsurePicoControllerVisual(Transform camOffset, string name, string prefabPath)
    {
        var existing = camOffset.Find(name);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        var root = new GameObject(name);
        root.transform.SetParent(camOffset, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab != null)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
        }
        else
        {
            Debug.LogWarning("[CPROfficeBuilder] Controller prefab not found at " + prefabPath);
        }

        root.SetActive(false);
        return root;
    }

    static Button CreateHeaderTextButton(Transform header, string name, float x, float y, float w, float h, string labelText, Color bgColor, out TextMeshProUGUI labelOut)
    {
        var img = Img(name, header, x, y, w, h, bgColor, 1.4f);
        img.raycastTarget = true;
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        labelOut = Txt("Label", img.transform, 4, 0, w - 8, h, labelText, 16, semibold, Ink, TextAlignmentOptions.Center);
        labelOut.enableAutoSizing = true;
        labelOut.fontSizeMin = 12;
        labelOut.fontSizeMax = 16;
        return btn;
    }

    static Button CreateHeaderIconButton(Transform header, string name, float x, float y, float w, float h, Color bgColor, Sprite iconSprite, string iconName, out Image bgOut, out Image iconOut)
    {
        bgOut = Img(name, header, x, y, w, h, bgColor, 1.4f);
        bgOut.raycastTarget = true;
        var btn = bgOut.gameObject.AddComponent<Button>();
        btn.targetGraphic = bgOut;

        var iconGo = new GameObject(iconName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(bgOut.transform, false);
        var irt = iconGo.GetComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
        irt.pivot = new Vector2(0.5f, 0.5f);
        irt.anchoredPosition = Vector2.zero;
        irt.sizeDelta = new Vector2(24f, 24f);
        iconOut = iconGo.GetComponent<Image>();
        iconOut.sprite = iconSprite;
        iconOut.color = Color.white;
        iconOut.preserveAspect = true;
        iconOut.raycastTarget = false;
        return btn;
    }

    // An empty camera-attached canvas: the screenshot toast and REC badge parent themselves to it.
    // The old depth/BPM mini-HUD that lived here was removed (it blocked the view; the wall screen and HUDWindow show the same numbers).
    static void BuildCameraHudCanvas(Transform mainCamTransform)
    {
        var existing = mainCamTransform.Find("Camera_HUD_Canvas");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        var canvasGo = new GameObject("Camera_HUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(mainCamTransform, false);
        var crt = canvasGo.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = Vector2.zero;
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.localPosition = new Vector3(0.057f, 0.047f, 0.1f);
        crt.localRotation = Quaternion.identity;
        crt.localScale = new Vector3(0.00072f, 0.00072f, 0.00072f);
        crt.sizeDelta = new Vector2(400f, 250f);
        var canvasComp = canvasGo.GetComponent<Canvas>();
        canvasComp.renderMode = RenderMode.WorldSpace;
        canvasComp.sortingOrder = 50;
    }

    static CPRDashboardView.Tile TileUI(Transform parent, float x, float y, float w, float h, string label, string unit)
    {
        var t = new CPRDashboardView.Tile();
        t.background = Img("Tile_" + label, parent, x, y, w, h, Card, 1.6f);
        Txt("Label", t.background.transform, 22, 14, w - 44, 30, label, 20, regular, Muted, TextAlignmentOptions.TopLeft);
        t.unit = unit;
        t.value = Txt("Value", t.background.transform, 22, 52, w - 32, 64, "–", 52, bold, Ink, TextAlignmentOptions.BottomLeft);
        t.value.textWrappingMode = TextWrappingModes.NoWrap;
        t.status = Txt("Status", t.background.transform, 22, h - 44, w - 34, 28, "", 21, semibold, Muted, TextAlignmentOptions.TopLeft);
        t.status.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // Rate as a swim pace clock: needle over a 60-160 /min scale, 100-120 arc in green, rim = time left in the cycle.
    static void BuildPaceClock(Transform parent, CPRDashboardView view, float x, float y, float d)
    {
        var disc = GenSprite("Disc", 256, 0, false, (px, py) => Annulus(px, py, 256, 0f));
        var rim = GenSprite("RingThin", 256, 0, false, (px, py) => Annulus(px, py, 256, 0.93f));
        var band = GenSprite("RingBand", 256, 0, false, (px, py) => Annulus(px, py, 256, 0.84f));

        var face = Img("PaceClock", parent, x, y, d, d, Card, 1f);
        face.sprite = disc; face.type = Image.Type.Simple;
        var c = face.transform;
        Ring(c, "RimTrack", d, rim, Line, 1f, 0f);
        view.timerRing = Ring(c, "RimTime", d, rim, Ink, 1f, 0f);

        float sweep = CPRDashboardView.DialSweep;
        float inset = d - 64;
        Ring(c, "ScaleTrack", inset, band, Line, 2 * sweep / 360f, sweep);
        float a100 = CPRDashboardView.DialAngle(100f), a120 = CPRDashboardView.DialAngle(120f);
        Ring(c, "TargetArc", inset, band, Good, (a120 - a100) / 360f, -a100);

        float r = d / 2f;
        for (int bpm = 60; bpm <= 160; bpm += 10)
        {
            float ang = CPRDashboardView.DialAngle(bpm);
            bool major = bpm == 60 || bpm == 100 || bpm == 120 || bpm == 160;
            var tick = Img("Tick" + bpm, c, 0, 0, major ? 4 : 3, major ? 20 : 12, major ? Ink : Muted, 4f);
            tick.sprite = SolidSprite(); tick.type = Image.Type.Simple; // a 9-slice on 3 px rects draws lens-shaped slivers
            Center(tick.rectTransform, Polar(r - 48 - (major ? 10 : 6), ang));
            tick.rectTransform.localRotation = Quaternion.Euler(0, 0, -ang);
            if (!major) continue;
            var lbl = Txt("Label" + bpm, c, 0, 0, 56, 28, bpm.ToString(), 18, semibold, bpm == 100 || bpm == 120 ? Good : Dim, TextAlignmentOptions.Center);
            Center(lbl.rectTransform, Polar(r - 92, ang));
        }

        var needle = Img("Needle", c, 0, 0, 10, r - 56, Lifeguard, 4f);
        Center(needle.rectTransform, Vector2.zero);
        needle.rectTransform.pivot = new Vector2(0.5f, 0f);
        needle.rectTransform.localRotation = Quaternion.Euler(0, 0, -CPRDashboardView.DialAngle(CPRDashboardView.BpmMin));
        view.rateNeedle = needle.rectTransform;
        var hub = Img("Hub", c, 0, 0, 40, 40, Lifeguard, 1f);
        hub.sprite = disc; hub.type = Image.Type.Simple;
        Center(hub.rectTransform, Vector2.zero);

        view.rateTile = new CPRDashboardView.Tile { unit = "/นาที" };
        view.rateTile.value = Txt("Rate", c, 0, 0, 220, 80, "–", 72, bold, Ink, TextAlignmentOptions.Center);
        view.rateTile.value.textWrappingMode = TextWrappingModes.NoWrap;
        Center(view.rateTile.value.rectTransform, new Vector2(0, -108));
        view.rateTile.status = Txt("RateStatus", c, 0, 0, 220, 30, "", 21, semibold, Muted, TextAlignmentOptions.Center);
        Center(view.rateTile.status.rectTransform, new Vector2(0, -154));
    }

    // Depth as a pool depth marker on the same 0-7 cm scale as the wave: water rises with the press,
    // a chalk line holds the last compression's depth, 5-6 cm band in green.
    static void BuildDepthMarker(Transform parent, CPRDashboardView view, float x, float y, float w, float h)
    {
        var well = Img("DepthMarker", parent, x, y, w, h, Card, 1.6f);
        var m = well.transform;
        Txt("Label", m, 18, 10, w - 36, 30, "ความลึก", 20, regular, Muted, TextAlignmentOptions.TopLeft);
        const float sx = 22, sy = 52, sw = 40; float sh = h - 168;
        var scale = Img("Scale", m, sx, sy, sw, sh, Line, 4f).rectTransform;
        var bandImg = Img("TargetBand", scale, 0, sh * (1 - 6f / 7f), sw, sh / 7f, new Color(Good.r, Good.g, Good.b, 0.55f), 8f);
        var water = Img("Water", scale, 0, 0, sw, 0, Water, 4f).rectTransform;
        water.anchorMin = water.anchorMax = water.pivot = Vector2.zero;
        water.anchoredPosition = Vector2.zero;
        view.depthWater = water;
        bandImg.transform.SetAsLastSibling();
        var peak = Img("LastPress", scale, -8, 0, sw + 16, 4, Ink, 8f).rectTransform;
        peak.anchorMin = peak.anchorMax = Vector2.zero;
        peak.pivot = new Vector2(0, 0.5f);
        peak.anchoredPosition = new Vector2(-8, 0);
        view.depthPeakMark = peak;
        for (int cm = 0; cm <= 7; cm++)
        {
            bool target = cm == 5 || cm == 6;
            Txt("Cm" + cm, m, sx + sw + 10, sy + sh * (1 - cm / 7f) - 12, 40, 24, cm.ToString(), 18, target ? semibold : regular, target ? Good : Dim, TextAlignmentOptions.MidlineLeft);
        }

        view.depthTile = new CPRDashboardView.Tile { unit = "ซม." };
        view.depthTile.value = Txt("Value", m, 18, sy + sh + 18, w - 24, 56, "–", 46, bold, Ink, TextAlignmentOptions.BottomLeft);
        view.depthTile.value.textWrappingMode = TextWrappingModes.NoWrap;
        view.depthTile.status = Txt("Status", m, 18, h - 38, w - 24, 28, "", 20, semibold, Muted, TextAlignmentOptions.TopLeft);
        view.depthTile.status.textWrappingMode = TextWrappingModes.NoWrap;
    }

    static Image Ring(Transform parent, string name, float size, Sprite sprite, Color c, float fill, float rotZ)
    {
        var img = Img(name, parent, 0, 0, size, size, c, 1f);
        img.sprite = sprite; img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top; img.fillClockwise = true;
        img.fillAmount = fill;
        Center(img.rectTransform, Vector2.zero);
        img.rectTransform.localRotation = Quaternion.Euler(0, 0, rotZ);
        return img;
    }

    static void Center(RectTransform rt, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
    }

    // Clockwise degrees from the top -> offset from the centre.
    static Vector2 Polar(float r, float deg) =>
        new Vector2(r * Mathf.Sin(deg * Mathf.Deg2Rad), r * Mathf.Cos(deg * Mathf.Deg2Rad));

    // Anti-aliased ring alpha: inner = 0 gives a full disc.
    static float Annulus(int x, int y, int size, float inner)
    {
        float r = size / 2f, d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
        return Mathf.Clamp01(r - d) * (inner <= 0 ? 1f : Mathf.Clamp01(d - inner * r));
    }

    static void BuildHud(RectTransform hud, CPRDashboardView view)
    {
        var win = hud.parent;
        var head = GameObject.Find("XR Origin (VR)/Camera Offset/Main Camera").transform;
        // Low beside the patient's chest on the player's left, tilted up at the head: visible while
        // looking down to compress, and clear of the dashboard's Next button.
        win.position = new Vector3(-2.1f, 1.5f, -2.2f);
        win.rotation = Quaternion.LookRotation(win.position - head.position);
        hud.localScale = Vector3.one * 0.0047f; // ~0.58 m tall at real scale: readable from standing height
        foreach (var n in new[] { "PanelBG", "Gauge", "Depth", "Rate" })
        {
            var t = hud.Find(n);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        foreach (Transform c in hud)
            if (c.name != "GrabBar") c.gameObject.SetActive(false);
        hud.sizeDelta = new Vector2(300, 320);

        var bg = Img("PanelBG", hud, 0, 0, 300, 320, Bezel, 1.6f);
        bg.transform.SetAsFirstSibling();
        Img("Screen", bg.transform, 6, 6, 288, 308, ScreenBg, 2f);

        var gauge = Img("Gauge", hud, 24, 24, 36, 272, Line, 4f); // same 0-7 cm marker as the dashboard
        var band = Img("TargetBand", gauge.transform, 0, 272 * (1 - 6f / 7f), 36, 272 / 7f, new Color(Good.r, Good.g, Good.b, 0.55f), 4f);
        var fill = Img("Fill", gauge.transform, 0, 0, 36, 0, Water, 4f);
        var frt = fill.rectTransform;
        frt.anchorMin = frt.anchorMax = new Vector2(0, 0);
        frt.pivot = new Vector2(0, 0);
        frt.anchoredPosition = Vector2.zero;
        band.transform.SetAsLastSibling();
        view.hudGaugeFill = frt;

        var depth = Rect("Depth", hud, 84, 24, 196, 130);
        Txt("Label", depth, 0, 0, 196, 28, "ความลึก", 20, regular, Muted, TextAlignmentOptions.TopLeft);
        view.hudDepthValue = Txt("Value", depth, 0, 28, 196, 64, "–", 54, bold, Ink, TextAlignmentOptions.BottomLeft);
        view.hudDepthStatus = Txt("Status", depth, 0, 96, 196, 28, "", 20, semibold, Good, TextAlignmentOptions.TopLeft);

        var rate = Rect("Rate", hud, 84, 166, 196, 130);
        Txt("Label", rate, 0, 0, 196, 28, "จังหวะ", 20, regular, Muted, TextAlignmentOptions.TopLeft);
        view.hudRateValue = Txt("Value", rate, 0, 28, 196, 64, "–", 54, bold, Ink, TextAlignmentOptions.BottomLeft);
        view.hudRateStatus = Txt("Status", rate, 0, 96, 196, 28, "", 20, semibold, Good, TextAlignmentOptions.TopLeft);
    }

    // ------------------------------------------------------------------ UI helpers (top-left coordinates, like the mockup)

    static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        TopLeft(rt, x, y, w, h);
        return rt;
    }

    static void TopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        var p = rt.localPosition; p.z = 0; rt.localPosition = p;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    // radius: smaller multiplier = rounder corners (the sprite has a 30 px corner)
    static Image Img(string name, Transform parent, float x, float y, float w, float h, Color c, float radiusMul)
    {
        var rt = Rect(name, parent, x, y, w, h);
        rt.gameObject.AddComponent<CanvasRenderer>();
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = rounded; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = radiusMul;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI Txt(string name, Transform parent, float x, float y, float w, float h, string text, float size, TMP_FontAsset font, Color c, TextAlignmentOptions align)
    {
        var rt = Rect(name, parent, x, y, w, h);
        rt.gameObject.AddComponent<CanvasRenderer>();
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = ThaiLineBreaker.Insert(text);
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        Restyle(t, null, size, font, c);
        return t;
    }

    static void Restyle(TextMeshProUGUI t, string text, float size, TMP_FontAsset font, Color c)
    {
        if (t == null) return;
        if (text != null) t.text = text;
        t.font = font;
        t.fontSharedMaterial = font.material;
        t.fontSize = size;
        t.fontStyle = FontStyles.Normal;
        t.color = c;
        EnableThaiMarks(t);
        EditorUtility.SetDirty(t);
    }

    // Thai vowel and tone marks need the font's mark positioning, which TMP leaves off by default.
    static void EnableThaiMarks(TextMeshProUGUI t)
    {
        var prop = typeof(TextMeshProUGUI).GetProperty("fontFeatures");
        if (prop == null) return;
        var list = (IList)prop.GetValue(t);
        var enumType = list.GetType().GetGenericArguments()[0];
        foreach (var tag in new[] { "kern", "mark", "mkmk" })
        {
            var v = System.Enum.Parse(enumType, tag);
            if (!list.Contains(v)) list.Add(v);
        }
        prop.SetValue(t, list);
    }

    // White texture with the given alpha per pixel, saved once under CPROffice and imported as a sprite.
    static Sprite GenSprite(string name, int size, int border, bool repeat, System.Func<int, int, float> alpha)
    {
        string path = GenDir + "/" + name + ".png";
        // Generated once: after editing a generator below, delete its PNG so it is redrawn.
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(GenDir);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, alpha(x, y)));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = Vector4.one * border;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        // Mipmaps: thin grout and rim lines shimmer on a wall screen 2 m away without them.
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer != null && !importer.mipmapEnabled) { importer.mipmapEnabled = true; importer.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite SolidSprite() => GenSprite("Solid", 4, 0, false, (x, y) => 1f);

    // Drawn icons in the same white-on-colour style as the capture/record sprites.
    static Sprite InfoIcon() => GenSprite("IconInfo", 64, 0, false, (x, y) =>
    {
        float dot = Mathf.Clamp01(6.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 50)));
        float bar = x >= 27 && x < 37 && y >= 8 && y < 39 ? 1f : 0f;
        return Mathf.Max(dot, bar);
    });

    static Sprite CloseIcon() => GenSprite("IconClose", 64, 0, false, (x, y) =>
    {
        float px = x + 0.5f - 32, py = y + 0.5f - 32;
        if (Mathf.Abs(px) > 20 || Mathf.Abs(py) > 20) return 0f;
        float d = Mathf.Min(Mathf.Abs(px - py), Mathf.Abs(px + py)) / 1.414f;
        return Mathf.Clamp01(4.5f - d);
    });

    static void IconChild(Transform button, string name, Sprite sprite)
    {
        var old = button.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var img = Img(name, button, 0, 0, 26, 26, Ink, 1f);
        img.sprite = sprite; img.type = Image.Type.Simple; img.preserveAspect = true;
        Center(img.rectTransform, Vector2.zero);
    }

    static Sprite RoundedSprite()
    {
        string path = GenDir + "/RoundedRect.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(GenDir);
            const int size = 64, r = 30;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (size - r)));
                    float dy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (size - r)));
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = new Vector4(31, 31, 31, 31);
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out var c);
        return c;
    }
}
