using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Instala la moto a partir del FBX crudo (veiculo.fbx, exportado a mano desde Blender).
/// Construye el prefab que MotorcycleVehicleController espera:
///  - agrupa las piezas de rueda por su nombre (listas generadas de los grupos de
///    vertices del archivo original, no a mano),
///  - coloca los pivotes de giro en los ejes medidos de la geometria,
///  - escala la moto a la medida del juego (entreEjes objetivo, igual al prototipo),
///  - descarta las piezas guia (Textos, aros WGT, carroserias sin grupo),
///  - reemplaza las instancias del prototipo en toda escena y borra el prefab viejo.
/// Todo se mide del FBX importado. Menu: Tools/CyberShooter/Moto Ducati.
/// </summary>
public static class MotoDucatiInstaller
{
    const string FbxPathPref  = "Assets/_Project/Models/veiculo.fbx";
    const string FbxPathAlt   = "Assets/_Project/Models/MotoDucati/MotoDucati.fbx";
    const string NewPrefabPath = "Assets/_Project/Prefabs/Vehicles/PF_Motocicleta_Ducati.prefab";
    const string OldPrefabPath = "Assets/_Project/Prefabs/Vehicles/PF_Motorcycle_Prototype.prefab";
    const string OldPrefabGuid = "8b7d7e3157dff764194c5ddef3257cf5";
    const float  RestLength = 0.18f;      // metros (espacio fisico real del juego)
    const float  TargetWheelbase = 1.4707f; // entreEjes del prototipo en metros

    static float s_axleMidHeight; // altura real del eje medio sobre el suelo (mundo)

    // ---------- listas generadas de los grupos de vertices del blend ----------
    // La comparacion quita espacios y acentos, asi que estos nombres son seguros.
    static readonly string[] FrontNames =
    {
        "CAUCHO DE ADELANTE", "CAUCHO DE ADELANTE.001", "CAUCHO DE ADELANTE.002",
        "CAUCHO DE ADELANTE.007", "CAUCHO DE ADELANTE.008", "CAUCHO DE ADELANTE.009",
    };
    static readonly string[] RearNames =
    {
        "CAUCHO DE ATRAS .001", "CAUCHO DE ATRAS .008", "CAUCHO DE ATRAS .009",
        "CAUCHO DE ATRAS .010", "CAUCHO DE ATRAS .011",
    };
    static readonly string[] JunkNames =
    {
        "carroseria.014", "carroseria.016", "carroseria.017",
        "Texto", "Texto.001", "Texto.002", "Texto.003", "Texto.005", "WGT_aro", "WGT_aro_suelo",
        "Círculo.006", "Círculo.007",
        "CAUCHO DE ATRAS .012", // plancha estirada (guia/decal), infla la medida del radio
        "caucho.003", // plancha 2x2 m pegada a la moto (guia/decal), infla la altura y el largo
    };

    static HashSet<string> s_front, s_rear, s_junk;

    [MenuItem("Tools/CyberShooter/Moto Ducati/Instalar (FBX + prefab + escenas)")]
    public static void Install()
    {
        try { Run(); }
        catch (Exception e) { Debug.LogError("[Moto] Fallo: " + e); }
    }

    static void Run()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        string fbxPath = FbxPathPref;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null)
            fbxPath = FbxPathAlt;
        AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null)
            throw new Exception("No se encontro " + fbxPath + " ni " + FbxPathAlt);

        GameObject oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OldPrefabPath);
        if (oldPrefab == null)
            Debug.LogWarning("[Moto] No existe el prefab prototipo; se usaran valores por defecto.");

        s_front = NormalizeSet(FrontNames);
        s_rear = NormalizeSet(RearNames);
        s_junk = NormalizeSet(JunkNames);

        GameObject build = UnityEngine.Object.Instantiate(fbx);
        build.name = "MotoDucati_Build";
        build.transform.position = Vector3.zero;
        try
        {
            // ---------- clasificar piezas por nombre ----------
            // Las piezas de hule (llantas) se detectan por nombre y luego se
            // reparten por GEOMETRIA: los nombres del FBX traen piezas cruzadas
            // (hay "CAUCHO DE ATRAS" junto al eje delantero), asi que el reparto
            // por nombre juntaba las dos ruedas en un cluster fallando todo.
            List<Transform> rubberLeaves = new List<Transform>();
            List<Transform> bodyLeaves = new List<Transform>();
            List<Transform> junk = new List<Transform>();
            foreach (Transform t in build.GetComponentsInChildren<Transform>(true))
            {
                MeshFilter mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string n = Norm(t.name);
                if (s_junk.Contains(n)) junk.Add(t);
                else if (n.Contains("CAUCHO")) rubberLeaves.Add(t);
                else bodyLeaves.Add(t);
            }
            foreach (Transform t in junk) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (rubberLeaves.Count < 2)
            {
                Debug.LogError("[Moto] Piezas de hule insuficientes: " + rubberLeaves.Count);
                throw new Exception("No encontre piezas de llanta (CAUCHO) en el FBX.");
            }

            // reparto por eje longitudinal del modelo
            Bounds modelB = BoundsOf(new List<Transform> { build.transform });
            int longAxis = modelB.size.x > modelB.size.z ? 0 : 2;
            List<float> projections = new List<float>();
            foreach (Transform t in rubberLeaves)
            {
                Vector3 c = BoundsOf(new List<Transform> { t }).center;
                projections.Add(longAxis == 0 ? c.x - modelB.center.x : c.z - modelB.center.z);
            }
            projections.Sort();
            float medianProj = projections[projections.Count / 2];
            List<Transform> groupLow = new List<Transform>();
            List<Transform> groupHigh = new List<Transform>();
            int adelHigh = 0, adelLow = 0;
            foreach (Transform t in rubberLeaves)
            {
                Vector3 c = BoundsOf(new List<Transform> { t }).center;
                float p = longAxis == 0 ? c.x - modelB.center.x : c.z - modelB.center.z;
                if (p >= medianProj) { groupHigh.Add(t); if (Norm(t.name).Contains("ADELANTE")) adelHigh++; }
                else { groupLow.Add(t); if (Norm(t.name).Contains("ADELANTE")) adelLow++; }
            }
            List<Transform> frontLeaves = adelHigh >= adelLow ? groupHigh : groupLow;
            List<Transform> rearLeaves = frontLeaves == groupHigh ? groupLow : groupHigh;
            Debug.Log("[Moto] Hule por geometria: delanteras=" + frontLeaves.Count +
                      " traseras=" + rearLeaves.Count + "(ADELANTE alto=" + adelHigh + ", bajo=" + adelLow + ")");
            Debug.Log("[Moto] Piezas: cuerpo=" + bodyLeaves.Count + " delanteras=" + frontLeaves.Count +
                      " traseras=" + rearLeaves.Count + " descartadas=" + junk.Count);

            // ---------- medidas (en unidades crudas del FBX) ----------
            // clusters robustos: descarta piezas lejanas al grupo (detalles de
            // goma pegados a la carroceria lejana) antes de medir eje/radio.
            Bounds fB = RobustClusterBounds(frontLeaves);
            Bounds rB = RobustClusterBounds(rearLeaves);
            Vector3 frontAxle = fB.center;
            Vector3 rearAxle = rB.center;
            Vector3 forward = frontAxle - rearAxle;
            forward.y = 0f;
            float rawWheelbase = Flat(forward).magnitude;
            if (rawWheelbase < 0.0001f)
                throw new Exception("No se pudo deducir la orientacion (ejes coincidentes).");
            forward /= rawWheelbase;
            float frontRadius = Mathf.Max(0.05f, Mathf.Max(fB.extents.y, fB.extents.z));
            float rearRadius = Mathf.Max(0.05f, Mathf.Max(rB.extents.y, rB.extents.z));
            float groundRaw = Mathf.Min(fB.min.y, rB.min.y);
            Debug.Log("[Moto] Medidas crudas: entreEjes=" + rawWheelbase.ToString("F3") +
                      "m, radioD=" + frontRadius.ToString("F3") + ", radioT=" + rearRadius.ToString("F3"));

            // ---------- raiz del prefab (ras de suelo, mirando +Z) ----------
            GameObject rootGo = new GameObject("MotoDucati");
            Transform rootT = rootGo.transform;
            float f = TargetWheelbase / rawWheelbase; // escala uniforme a la medida del juego
            Vector3 mid = (frontAxle + rearAxle) * 0.5f;
            rootT.SetPositionAndRotation(new Vector3(mid.x, groundRaw, mid.z),
                                         Quaternion.LookRotation(forward, Vector3.up));
            rootT.localScale = Vector3.one * f;
            Func<Vector3, Vector3> toLocal = delegate (Vector3 world)
            {
                return Quaternion.Inverse(rootT.rotation) * (world - rootT.position) / f;
            };

            // ---------- visual (cuerpo) y ruedas ----------
            Transform visualRoot = Child(rootT, "VisualRoot");
            foreach (Transform p in bodyLeaves) p.SetParent(visualRoot, true);

            Transform frontPivot = BuildWheel(frontLeaves, rootT, toLocal, "Front");
            Transform rearPivot = BuildWheel(rearLeaves, rootT, toLocal, "Rear");

            // ---------- ruedas completas: rin/buje/discos giran con la rueda ----------
            // los aros metalicos quedaron clasificados como carroceria porque sus
            // nombres no dicen "caucho"; el pase geometrico los mueve al pivot.
            GrabWheelMetal(bodyLeaves, frontPivot, frontRadius, rootT, "Front");
            GrabWheelMetal(bodyLeaves, rearPivot, rearRadius, rootT, "Rear");
            Debug.Log("[Moto] Piezas metalicas de rueda re-agrupadas (Front/Rear). Carroceria restante: " + bodyLeaves.Count);

            Vector3 frontLocal = frontPivot.localPosition;
            Vector3 rearLocal = rearPivot.localPosition;
            s_axleMidHeight = (frontLocal.y + rearLocal.y) * 0.5f * f;

            // ---------- anclajes de suspension y jugador (metros reales) ----------
            Transform frontSusp = Child(rootT, "FrontSuspensionPoint");
            frontSusp.localPosition = frontLocal + Vector3.up * (RestLength / f);
            Transform rearSusp = Child(rootT, "RearSuspensionPoint");
            rearSusp.localPosition = rearLocal + Vector3.up * (RestLength / f);

            Bounds bodyB = BoundsOf(bodyLeaves);
            float topY = (bodyB.max.y - groundRaw) * f; // alto real en metros
            float seatY = Mathf.Clamp(topY * 0.82f, 0.55f, 1.05f);
            Transform seat = Child(rootT, "SeatAnchor");
            seat.localPosition = new Vector3(0f, seatY / f, -0.13f / f);
            Transform camAnchor = Child(rootT, "CameraAnchor");
            camAnchor.localPosition = new Vector3(0f, (seatY + 0.12f) / f, -0.04f / f);
            Transform exitPoint = Child(rootT, "ExitPoint");
            exitPoint.localPosition = new Vector3(1.15f / f, (frontLocal.y + rearLocal.y) * 0.5f, 0f);

            // ---------- colisionador del chasis, medido del modelo ----------
            BoxCollider box = rootGo.AddComponent<BoxCollider>();
            Bounds all = BoundsOf(rootT);
            Vector3 center = toLocal(all.center);
            Vector3 size = Abs(rootT.rotation * (all.extents * 2f)) / f;
            float bottom = center.y - size.y * 0.5f;
            if (bottom < 0.06f) center.y += 0.06f / f - bottom; // nunca atraviesa el suelo
            box.center = center;
            box.size = size;

            // ---------- cuerpo fisico (valores del prototipo) ----------
            // si el prefab prototipo ya no existe se conservan los mismos valores
            // desde la version previa de la propia Ducati (no reiniciar tuning).
            GameObject tuningSource = oldPrefab != null
                ? oldPrefab
                : AssetDatabase.LoadAssetAtPath<GameObject>(NewPrefabPath);
            Rigidbody rb = rootGo.AddComponent<Rigidbody>();
            rb.mass = 220f;
            rb.linearDamping = 0.12f;
            rb.angularDamping = 2.4f;
            CopyRigidBodyValues(tuningSource, rb);

            // ---------- controlador (parametros copiados del prototipo) ----------
            MotorcycleVehicleController controller = rootGo.AddComponent<MotorcycleVehicleController>();
            CopyScalarValues(tuningSource, controller);
            SerializedObject so = new SerializedObject(controller);
            Ref(so, "visualRoot", visualRoot);
            Ref(so, "frontSuspensionPoint", frontSusp);
            Ref(so, "rearSuspensionPoint", rearSusp);
            Ref(so, "frontWheelPivot", frontPivot);
            Ref(so, "rearWheelPivot", rearPivot);
            Ref(so, "frontWheelVisual", frontPivot.Find("FrontWheelVisual"));
            Ref(so, "rearWheelVisual", rearPivot.Find("RearWheelVisual"));
            Ref(so, "seatAnchor", seat);
            Ref(so, "exitPoint", exitPoint);
            Ref(so, "cameraAnchor", camAnchor);
            SerializedProperty radiusProp = so.FindProperty("wheelRadius");
            if (radiusProp != null) radiusProp.floatValue = (frontRadius + rearRadius) * 0.5f * f;
            so.ApplyModifiedProperties();

            // ---------- fuera el resto del FBX (armadura, camara, contenedores) ----------
            UnityEngine.Object.DestroyImmediate(build);

            // ---------- guardar el prefab ----------
            AssetDatabase.DeleteAsset(NewPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(rootGo, NewPrefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            AssetDatabase.SaveAssets();
            Debug.Log("[Moto] Prefab creado: " + NewPrefabPath + " (escala real x" + f.ToString("F3") + ")");

            // ---------- sustituir instancias en las escenas ----------
            int replaced = ReplaceInLoadedScenes();
            replaced += ReplaceInOtherSceneFiles();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(OldPrefabPath) != null)
            {
                AssetDatabase.DeleteAsset(OldPrefabPath);
                Debug.Log("[Moto] Prefab prototipo eliminado: " + OldPrefabPath);
            }

            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Moto] LISTO v3 (ruedas metal). Instancias reemplazadas: " + replaced +
                      ". Pulsa Play y entra en la moto con la tecla E.");
        }
        finally
        {
            if (build != null) UnityEngine.Object.DestroyImmediate(build);
        }
    }

    // ---------- utilidades ----------

    static Transform BuildWheel(List<Transform> leaves, Transform rootT,
                                Func<Vector3, Vector3> toLocal, string side)
    {
        Bounds b = BoundsOf(leaves);
        Transform pivot = Child(rootT, side + "WheelPivot");
        pivot.localPosition = toLocal(b.center);

        Transform visual = Child(pivot, side + "WheelVisual");

        // El controlador fija la rotacion del visual con Euler(0,0,+90)*Giro.
        // El -90 de este nodo huesped devuelve la geometria a su orientacion de
        // reposo y hace que el giro positivo ruede hacia adelante (convencion Unity).
        Transform meshes = Child(visual, side + "WheelMeshes");
        meshes.localRotation = Quaternion.Euler(0f, 0f, -90f);

        foreach (Transform p in leaves) p.SetParent(meshes, true);
        return pivot;
    }

    // Piezas metalicas del aro (rin, bujes, discos, radios) giran con la rueda:
    // cualquier carroceria cuyo centro caiga cerca del eje (cilindro del radio
    // de la llanta) pasa al pivot. Se excluyen bastidor y horquillas.
    static void GrabWheelMetal(List<Transform> bodyLeaves, Transform pivot,
                               float axleRadius, Transform rootT, string side)
    {
        Transform meshes = pivot.Find(side + "WheelVisual").Find(side + "WheelMeshes");
        Vector3 axle = pivot.position;
        Vector3 axleAxis = (rootT.rotation * Vector3.right).normalized;
        float radialLimit = axleRadius * 1.2f + 0.06f;
        float lateralLimit = 0.13f;
        List<Transform> grab = new List<Transform>();
        foreach (Transform p in bodyLeaves)
        {
            string n = Norm(p.name);
            if (n.Contains("TUBERIA") || n.Contains("CHASI")) continue; // bastidor/horquilla
            Bounds b = BoundsOf(new List<Transform> { p });
            float maxSize = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            bool rimLike = maxSize <= 0.78f && (!n.Contains("CILINDRO") || maxSize <= 0.12f);
            if (!rimLike) continue; // aros y discos son piezas planas pequenas; motor/bastidor no
            Vector3 rel = b.center - axle;
            float axial = Vector3.Dot(rel, axleAxis);
            float radial = (rel - axleAxis * axial).magnitude;
            if (Mathf.Abs(axial) <= lateralLimit && radial <= radialLimit)
                grab.Add(p);
        }
        foreach (Transform p in grab)
        {
            bodyLeaves.Remove(p);
            p.SetParent(meshes, true);
            Debug.Log("[Moto] Aro " + side + "+=" + p.name);
        }
    }

    static Transform Child(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return t;
    }

    static List<Transform> Children(Transform t)
    {
        List<Transform> list = new List<Transform>();
        foreach (Transform c in t) list.Add(c);
        return list;
    }

    static Bounds BoundsOf(List<Transform> nodes)
    {
        bool any = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        foreach (Transform t in nodes)
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
        if (!any) b = new Bounds(Vector3.zero, Vector3.one * 0.1f);
        return b;
    }

    // mide el cluster de la rueda descartando piezas atipicas (quedan a >2x la
    // distancia mediana del grupo): evita que un guardabarros remoto infle el
    // centro del eje y el radio de la rueda.
    static Bounds RobustClusterBounds(List<Transform> nodes)
    {
        bool any = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        // centroides por pieza
        Dictionary<Transform, Vector3> centers = new Dictionary<Transform, Vector3>();
        Vector3 median = Vector3.zero;
        foreach (Transform t in nodes)
        {
            Bounds cb = BoundsOf(new List<Transform> { t });
            centers[t] = cb.center;
            median += cb.center;
        }
        if (nodes.Count == 0) return b;
        median /= nodes.Count;

        List<float> distances = new List<float>();
        foreach (var kv in centers) distances.Add((kv.Value - median).magnitude);
        distances.Sort();
        float medianDist = Mathf.Max(0.001f, distances[distances.Count / 2] * 2f);

        foreach (Transform t in nodes)
        {
            if ((centers[t] - median).magnitude > medianDist) continue;
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        if (!any) return BoundsOf(nodes); // todo se descarto: fallback
        return b;
    }

    static Bounds BoundsOf(Transform node) { return BoundsOf(new List<Transform> { node }); }

    static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }
    static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

    // quita espacios, acentos y mayusculas para comparar nombres de piezas
    static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        string form = s.Normalize(System.Text.NormalizationForm.FormD);
        System.Text.StringBuilder sb = new System.Text.StringBuilder(form.Length);
        foreach (char c in form)
        {
            if (char.IsWhiteSpace(c)) continue;
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) ==
                System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    static HashSet<string> NormalizeSet(string[] arr)
    {
        HashSet<string> set = new HashSet<string>();
        foreach (string s in arr) set.Add(Norm(s));
        return set;
    }

    static void CopyScalarValues(GameObject oldPrefab, MotorcycleVehicleController target)
    {
        if (oldPrefab == null) return;
        MotorcycleVehicleController src = oldPrefab.GetComponent<MotorcycleVehicleController>();
        if (src == null) return;
        SerializedObject srcSo = new SerializedObject(src);
        SerializedObject cloneSo = new SerializedObject(target);
        SerializedProperty it = srcSo.GetIterator();
        bool enterChildren = true;
        while (it.Next(enterChildren))
        {
            enterChildren = false;
            if (it.propertyPath == "m_Script") continue;
            SerializedProperty prop = cloneSo.FindProperty(it.propertyPath);
            if (prop == null || !prop.editable) continue;
            switch (it.propertyType)
            {
                case SerializedPropertyType.Float: prop.floatValue = it.floatValue; break;
                case SerializedPropertyType.Integer: prop.intValue = it.intValue; break;
                case SerializedPropertyType.Boolean: prop.boolValue = it.boolValue; break;
                case SerializedPropertyType.LayerMask: prop.intValue = it.intValue; break;
                case SerializedPropertyType.String: prop.stringValue = it.stringValue; break;
                case SerializedPropertyType.Enum: prop.enumValueIndex = it.enumValueIndex; break;
            }
        }
        cloneSo.ApplyModifiedProperties();
    }

    static void CopyRigidBodyValues(GameObject oldPrefab, Rigidbody rb)
    {
        Rigidbody src = oldPrefab != null ? oldPrefab.GetComponent<Rigidbody>() : null;
        if (src == null) return;
        rb.mass = src.mass;
        rb.linearDamping = src.linearDamping;
        rb.angularDamping = src.angularDamping;
    }

    static void Ref(SerializedObject so, string field, Transform t)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogWarning("[Moto] Campo no encontrado en el controlador: " + field); return; }
        if (t != null) p.objectReferenceValue = t;
        else Debug.LogWarning("[Moto] Referencia vacia para " + field);
    }

    // ---------- sustitucion de instancias ----------

    static int ReplaceInLoadedScenes()
    {
        GameObject newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewPrefabPath);
        int n = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject go in scene.GetRootGameObjects())
                n += ReplaceUnder(go.transform, newPrefab);
            EditorSceneManager.MarkSceneDirty(scene);
        }
        return n;
    }

    static int ReplaceUnder(Transform t, GameObject newPrefab)
    {
        int count = 0;
        foreach (Transform child in Children(t))
            count += ReplaceUnder(child, newPrefab);

        if (PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) != t.gameObject) return count;
        GameObject asset = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
        if (asset == null) return count;
        string path = AssetDatabase.GetAssetPath(asset);
        if (!path.EndsWith("PF_Motorcycle_Prototype.prefab", StringComparison.OrdinalIgnoreCase)) return count;

        Transform parent = t.parent;
        Vector3 pos = t.position;
        Quaternion rot = t.rotation;
        Vector3 scale = t.localScale;
        string name = t.gameObject.name;
        bool active = t.gameObject.activeSelf;
        UnityEngine.Object.DestroyImmediate(t.gameObject);

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab);
        inst.transform.SetParent(parent, true);
        inst.transform.position = pos + Vector3.up * s_axleMidHeight;
        inst.transform.rotation = rot;
        inst.transform.localScale = scale;
        inst.name = name;
        inst.SetActive(active);
        return count + 1;
    }

    static int ReplaceInOtherSceneFiles()
    {
        GameObject newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewPrefabPath);
        int total = 0;
        HashSet<string> handled = new HashSet<string>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            handled.Add(SceneManager.GetSceneAt(i).path);

        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || handled.Contains(path)) continue;
            string text;
            try { text = File.ReadAllText(path); }
            catch { continue; }
            if (!text.Contains(OldPrefabGuid)) continue;

            Debug.Log("[Moto] Escena adicional contiene el prototipo; actualizando: " + path);
            Scene extra = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            foreach (GameObject go in extra.GetRootGameObjects())
                total += ReplaceUnder(go.transform, newPrefab);
            EditorSceneManager.MarkSceneDirty(extra);
            EditorSceneManager.SaveScene(extra);
            EditorSceneManager.CloseScene(extra, true);
        }
        return total;
    }
}
