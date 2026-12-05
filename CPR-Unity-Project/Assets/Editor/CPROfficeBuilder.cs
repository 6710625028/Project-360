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

    static readonly Color Ink = Hex("F2F4F5");
    static readonly Color Muted = Hex("C4CBD2");
    static readonly Color Dim = Hex("9AA3AD");
    static readonly Color Good = Hex("3DD6A3");
    static readonly Color Panel = new Color(0.047f, 0.058f, 0.075f, 1f); // opaque: a see-through panel lets the floor show behind the text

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
        var hud = GameObject.Find("HUDWindow/Camera_HUD_Canvas").GetComponent<RectTransform>();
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
        foreach (var n in new[] { "Header/InfoButton", "IntroGroup/Image", "CompressionGroup/WaveCard/GraphPanel" })
        {
            var t = canvas.Find(n);
            if (t != null) t.SetParent(canvas, false);
        }
        var gp = canvas.Find("GraphPanel");
        if (gp != null) gp.SetParent(canvas.Find("SimulatorContainer"), false);
        foreach (var n in new[] { "PanelBG", "Header", "IntroGroup", "CompressionGroup", "SummaryGroup", "Footer" })
        {
            var t = canvas.Find(n);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        canvas.sizeDelta = new Vector2(920, 640);
        canvas.localScale = Vector3.one * 0.0045f; // ~1.6 x 1.1 m at real scale: a large wall screen, not a cinema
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

        var bg = Img("PanelBG", canvas, 0, 0, 920, 640, Panel, 2f);
        bg.transform.SetAsFirstSibling();
        bg.raycastTarget = false;

        // Header: step chips, timer, info
        var header = Rect("Header", canvas, 28, 22, 864, 48);
        string[] steps = { "1 พบเหตุ", "2 ตรวจการหายใจ", "3 โทร 1669", "4 กดหน้าอก", "5 สรุปผล" };
        view.stepChips = new Image[5];
        view.stepLabels = new TextMeshProUGUI[5];
        float x = 0;
        for (int i = 0; i < 5; i++)
        {
            var probe = Txt("probe", header, 0, 0, 400, 40, steps[i], 16, semibold, Dim, TextAlignmentOptions.Center);
            float w = probe.preferredWidth + 26;
            Object.DestroyImmediate(probe.gameObject);
            var chip = Img("Step" + (i + 1), header, x, 4, w, 40, Color.clear, 6f);
            view.stepChips[i] = chip;
            view.stepLabels[i] = Txt("Label", chip.transform, 0, 0, w, 40, steps[i], 16, semibold, Dim, TextAlignmentOptions.Center);
            x += w + 6;
        }
        var timer = Rect("TimerGroup", header, 640, 0, 170, 48);
        view.timerGroup = timer.gameObject;
        view.timerText = Txt("Time", timer, 0, 0, 100, 48, "02:00", 34, bold, Ink, TextAlignmentOptions.MidlineRight);
        Txt("Of", timer, 106, 6, 64, 40, "/ 2 นาที", 16, regular, Dim, TextAlignmentOptions.MidlineLeft);

        var info = canvas.Find("SummaryPanel/InfoButton") ?? canvas.Find("InfoButton");
        info.SetParent(header, false);
        TopLeft(info as RectTransform, 820, 2, 44, 44);
        info.GetComponent<Image>().sprite = rounded;
        info.GetComponent<Image>().type = Image.Type.Sliced;
        info.GetComponent<Image>().pixelsPerUnitMultiplier = 0.7f;
        info.GetComponent<Image>().color = new Color(1, 1, 1, 0.1f);
        Restyle(info.GetComponentInChildren<TextMeshProUGUI>(true), "i", 22, bold, Ink);

        // Steps 1-3: illustration + instruction
        var intro = Rect("IntroGroup", canvas, 28, 92, 864, 460);
        view.introGroup = intro.gameObject;
        var illus = canvas.Find("Image");
        illus.SetParent(intro, false);
        TopLeft(illus as RectTransform, 0, 0, 400, 300);
        illus.GetComponent<Image>().preserveAspect = true;
        view.instructionText = Txt("Instruction", intro, 428, 10, 436, 250, "", 30, semibold, Ink, TextAlignmentOptions.TopLeft);
        view.instructionText.lineSpacing = 10;
        view.instructionText.textWrappingMode = TextWrappingModes.NoWrap;
        Txt("Hint", intro, 428, 280, 436, 60, "มองปุ่ม ถัดไป ค้างไว้ 1 วินาที เพื่อไปขั้นต่อไป", 18, regular, Dim, TextAlignmentOptions.TopLeft);

        // Step 4: tiles, waveform, feedback
        var comp = Rect("CompressionGroup", canvas, 28, 88, 864, 470);
        view.compressionGroup = comp.gameObject;
        float tw = (864 - 3 * 14) / 4f;
        view.depthTile = TileUI(comp, 0, tw, "ความลึก", "ซม.");
        view.rateTile = TileUI(comp, 1, tw, "จังหวะ", "/นาที");
        view.recoilTile = TileUI(comp, 2, tw, "ปล่อยคืนสุด", "%");
        view.ccfTile = TileUI(comp, 3, tw, "เวลากดจริง (CCF)", "%");

        var card = Img("WaveCard", comp, 0, 166, 864, 222, new Color(1, 1, 1, 0.04f), 2f);
        Txt("Title", card.transform, 20, 12, 400, 28, "คลื่นการกด", 16, regular, Muted, TextAlignmentOptions.TopLeft);
        Img("Swatch", card.transform, 640, 19, 14, 10, new Color(Good.r, Good.g, Good.b, 0.35f), 8f);
        Txt("Legend", card.transform, 660, 12, 190, 28, "ช่วงเป้าหมาย 5–6 ซม.", 16, regular, Muted, TextAlignmentOptions.TopLeft);
        string[] ticks = { "7", "5", "3", "0" };
        float[] tickCm = { 7, 5, 3, 0 };
        for (int i = 0; i < 4; i++)
            Txt("Tick" + ticks[i], card.transform, 16, 48 + 156 * (1 - tickCm[i] / 7f) - 10, 30, 20, ticks[i], 14, regular, Dim, TextAlignmentOptions.MidlineRight);
        var graph = canvas.Find("SimulatorContainer/GraphPanel");
        graph.SetParent(card.transform, false);
        TopLeft(graph as RectTransform, 56, 48, 788, 156);
        var g = graph.GetComponent<UIGraphRenderer>();
        g.lineColor = Ink; g.lineThickness = 4f;
        g.targetZoneColor = new Color(Good.r, Good.g, Good.b, 0.22f);
        g.targetLineColor = new Color(Good.r, Good.g, Good.b, 0.6f);
        g.dangerLineColor = new Color(0.96f, 0.71f, 0.28f, 0.6f);
        g.baselineColor = new Color(1, 1, 1, 0.18f);
        EditorUtility.SetDirty(g);

        view.feedbackText = Txt("Feedback", comp, 0, 404, 680, 52, "", 26, semibold, Ink, TextAlignmentOptions.MidlineLeft);
        Txt("ScoreLabel", comp, 690, 404, 80, 52, "คะแนน", 16, regular, Muted, TextAlignmentOptions.MidlineRight);
        view.scoreText = Txt("Score", comp, 774, 396, 90, 64, "100", 46, bold, Ink, TextAlignmentOptions.MidlineRight);

        // Step 5: summary
        var sum = Rect("SummaryGroup", canvas, 28, 92, 864, 460);
        view.summaryGroup = sum.gameObject;
        var scoreCard = Img("ScoreCard", sum, 0, 0, 300, 440, new Color(1, 1, 1, 0.05f), 2f);
        Txt("Label", scoreCard.transform, 28, 28, 244, 30, "คะแนนรวม", 20, regular, Muted, TextAlignmentOptions.TopLeft);
        view.sumScore = Txt("Score", scoreCard.transform, 28, 66, 244, 140, "0", 120, bold, Ink, TextAlignmentOptions.TopLeft);
        Txt("Of", scoreCard.transform, 28, 214, 244, 30, "จาก 100", 18, regular, Dim, TextAlignmentOptions.TopLeft);
        view.sumVerdict = Txt("Verdict", scoreCard.transform, 28, 260, 244, 120, "", 26, semibold, Good, TextAlignmentOptions.TopLeft);
        string[] labels = { "ความลึกถูกต้อง", "จังหวะถูกต้อง", "ปล่อยคืนสุด", "เวลากดจริง (CCF)", "จำนวนครั้งที่กด", "หยุดเกิน 2 วินาที (ครั้ง)", "เวลาที่ใช้", "" };
        var vals = new TextMeshProUGUI[7];
        float cw = (548 - 14) / 2f;
        for (int i = 0; i < 7; i++)
        {
            float cx = 316 + (i % 2) * (cw + 14), cy = (i / 2) * 112;
            var c = Img("Stat" + i, sum, cx, cy, cw, 98, new Color(1, 1, 1, 0.05f), 2.5f);
            Txt("Label", c.transform, 20, 14, cw - 40, 26, labels[i], 16, regular, Muted, TextAlignmentOptions.TopLeft);
            vals[i] = Txt("Value", c.transform, 20, 40, cw - 40, 48, "–", 36, bold, Ink, TextAlignmentOptions.TopLeft);
        }
        view.sumDepth = vals[0]; view.sumRate = vals[1]; view.sumRecoil = vals[2]; view.sumCcf = vals[3];
        view.sumCount = vals[4]; view.sumPauses = vals[5]; view.sumTime = vals[6];

        // Footer: simulator tools (left, step 4 only) and the Next button (right)
        var sim = canvas.Find("SimulatorContainer") as RectTransform;
        Stretch(sim);
        string[] simButtons = { "StartSimButton", "AutoDemoButton", "MockToggleButton" };
        for (int i = 0; i < 3; i++)
        {
            var b = sim.Find(simButtons[i]) as RectTransform;
            TopLeft(b, 28 + i * 150, 580, 140, 40);
            var im = b.GetComponent<Image>();
            im.sprite = rounded; im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 1.6f; im.color = new Color(1, 1, 1, 0.08f);
            var l = b.GetComponentInChildren<TextMeshProUGUI>(true);
            Restyle(l, null, 15, regular, Muted);
            l.enableAutoSizing = true; l.fontSizeMin = 11; l.fontSizeMax = 15;
        }
        TopLeft(sim.Find("DepthSlider") as RectTransform, 482, 590, 150, 20);

        var next = canvas.Find("NextButton") as RectTransform;
        TopLeft(next, 712, 572, 180, 52);
        var nimg = next.GetComponent<Image>();
        nimg.sprite = rounded; nimg.type = Image.Type.Sliced; nimg.pixelsPerUnitMultiplier = 1.2f; nimg.color = Ink;
        var nl = next.Find("Label");
        if (nl != null) Object.DestroyImmediate(nl.gameObject);
        view.nextLabel = Txt("Label", next, 0, 0, 180, 52, "ถัดไป", 22, semibold, Hex("12161C"), TextAlignmentOptions.Center);
        next.SetAsLastSibling();

        // Info modal: dark card above everything
        var modal = canvas.Find("SummaryPanel/InfoModalPanel") ?? canvas.Find("InfoModalPanel");
        modal.SetParent(canvas, false);
        Stretch(modal as RectTransform);
        var mimg = modal.GetComponent<Image>();
        mimg.sprite = rounded; mimg.type = Image.Type.Sliced; mimg.pixelsPerUnitMultiplier = 2f; mimg.color = new Color(0.08f, 0.1f, 0.13f, 0.98f);
        var itext = modal.Find("InfoText") as RectTransform;
        TopLeft(itext, 40, 40, 780, 560);
        Restyle(itext.GetComponent<TextMeshProUGUI>(), null, 18, regular, Ink);
        var close = modal.Find("CloseInfoButton") as RectTransform;
        TopLeft(close, 852, 24, 44, 44);
        close.GetComponent<Image>().sprite = rounded; close.GetComponent<Image>().type = Image.Type.Sliced;
        close.GetComponent<Image>().pixelsPerUnitMultiplier = 0.7f; close.GetComponent<Image>().color = new Color(1, 1, 1, 0.12f);
        Restyle(close.GetComponentInChildren<TextMeshProUGUI>(true), "X", 20, bold, Ink);
        modal.SetAsLastSibling();

        BuildHud(hud, view);
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static CPRDashboardView.Tile TileUI(Transform parent, int i, float w, string label, string unit)
    {
        var t = new CPRDashboardView.Tile();
        t.background = Img("Tile" + i, parent, i * (w + 14), 0, w, 150, new Color(1, 1, 1, 0.05f), 2.5f);
        Txt("Label", t.background.transform, 18, 14, w - 36, 26, label, 17, regular, Muted, TextAlignmentOptions.TopLeft);
        t.unit = unit;
        t.value = Txt("Value", t.background.transform, 18, 38, w - 30, 66, "–", 52, bold, Ink, TextAlignmentOptions.BottomLeft);
        t.status = Txt("Status", t.background.transform, 18, 108, w - 30, 28, "", 17, semibold, Muted, TextAlignmentOptions.TopLeft);
        return t;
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

        var bg = Img("PanelBG", hud, 0, 0, 300, 320, Panel, 2f);
        bg.transform.SetAsFirstSibling();
        bg.raycastTarget = false;

        var gauge = Img("Gauge", hud, 24, 24, 36, 272, new Color(1, 1, 1, 0.08f), 4f);
        var band = Img("TargetBand", gauge.transform, 0, 272 * (1 - 6f / 7f), 36, 272 / 7f, new Color(Good.r, Good.g, Good.b, 0.4f), 4f);
        var fill = Img("Fill", gauge.transform, 0, 0, 36, 0, new Color(Ink.r, Ink.g, Ink.b, 0.85f), 4f);
        var frt = fill.rectTransform;
        frt.anchorMin = frt.anchorMax = new Vector2(0, 0);
        frt.pivot = new Vector2(0, 0);
        frt.anchoredPosition = Vector2.zero;
        band.transform.SetAsLastSibling();
        view.hudGaugeFill = frt;

        var depth = Rect("Depth", hud, 84, 24, 196, 130);
        Txt("Label", depth, 0, 0, 196, 24, "ความลึก", 16, regular, Muted, TextAlignmentOptions.TopLeft);
        view.hudDepthValue = Txt("Value", depth, 0, 22, 196, 64, "–", 52, bold, Ink, TextAlignmentOptions.BottomLeft);
        view.hudDepthStatus = Txt("Status", depth, 0, 90, 196, 26, "", 16, semibold, Good, TextAlignmentOptions.TopLeft);

        var rate = Rect("Rate", hud, 84, 166, 196, 130);
        Txt("Label", rate, 0, 0, 196, 24, "จังหวะ", 16, regular, Muted, TextAlignmentOptions.TopLeft);
        view.hudRateValue = Txt("Value", rate, 0, 22, 196, 64, "–", 52, bold, Ink, TextAlignmentOptions.BottomLeft);
        view.hudRateStatus = Txt("Status", rate, 0, 90, 196, 26, "", 16, semibold, Good, TextAlignmentOptions.TopLeft);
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
        t.text = text;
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
