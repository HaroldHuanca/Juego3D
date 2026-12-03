using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Prepara GI del local y genera lightmaps en el editor, nunca durante el juego.</summary>
[InitializeOnLoad]
public static class TiendaIluminacionSetup
{
    private const string ScenePath = "Assets/Final/Escenas/TiendaFinal.unity";
    private const string SettingsPath = "Assets/Final/Escenas/TiendaFinal/TiendaGI.lighting";
    private const string ModelPath = "Assets/6twelve/Models/6twelve.fbx";
    private const string ProbeName = "Probes GI tienda";
    private const string PendingKey = "TiendaGI.BakePending";
    private const string FailureKey = "TiendaGI.BakeFailure";
    private static readonly string RequestPath = Path.GetFullPath("Library/TiendaGI.request");
    private static readonly string SavedSceneRequestPath = Path.GetFullPath("Library/TiendaGI-saved-scene.request");
    private static readonly string StatusPath = Path.GetFullPath("Library/TiendaGI-status.txt");
    private static double nextCheck;
    private static string lastStatus;
    private static double stoppedSince = -1;
    private static bool checkedPreviousStatus;

    static TiendaIluminacionSetup()
    {
        EditorApplication.update += ProcessRequest;
        Lightmapping.bakeCompleted += BakeCompleted;
        Lightmapping.bakeCancelled += BakeCancelled;
        Application.logMessageReceived += CaptureBakeFailure;
    }

    private static void Status(string message)
    {
        if (lastStatus == message) return;
        lastStatus = message;
        File.WriteAllText(StatusPath, DateTime.UtcNow.ToString("O") + "\n" + message);
        Debug.Log("TIENDA_GI: " + message);
    }

    private static void ProcessRequest()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2;
        MonitorBake();
        bool useSavedScene = File.Exists(SavedSceneRequestPath);
        if (!useSavedScene && !File.Exists(RequestPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Status("ESPERANDO: salir de Play para preparar y hornear la escena.");
            return;
        }
        if (Lightmapping.isRunning) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            Status("ESPERANDO: abrir Assets/Final/Escenas/TiendaFinal.unity.");
            return;
        }
        if (useSavedScene && (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().isDirty))
        {
            Status("ESPERANDO: guardar los cambios de la escena y mantener solo la tienda abierta antes de hornear.");
            return;
        }
        // Consume the explicit one-shot request. Never repeat a bake after a compile.
        File.Delete(RequestPath);
        if (useSavedScene) File.Delete(SavedSceneRequestPath);
        try
        {
            if (useSavedScene) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PrepararYHornear();
        }
        catch (Exception exception)
        {
            SessionState.SetBool(PendingKey, false);
            Status("ERROR: " + exception.Message);
            Debug.LogException(exception);
        }
    }

    [MenuItem("Tools/Videojuego/Iluminacion/Preparar y hornear tienda")]
    public static void PrepararYHornear()
    {
        try
        {
            Preparar();
            SessionState.SetString(FailureKey, "");
            SessionState.SetBool(PendingKey, true);
            stoppedSince = -1;
            Status("HORNEANDO: " + Lightmapping.lightingSettings.lightmapper +
                "; calculando rebotes y probes. Esperar a la finalizacion.");
            if (!Lightmapping.BakeAsync())
                throw new InvalidOperationException("Unity no pudo iniciar el horneado. Revisar Lighting y consola.");
        }
        catch (Exception exception)
        {
            SessionState.SetBool(PendingKey, false);
            Status("ERROR: " + exception.Message);
            Debug.LogException(exception);
        }
    }

    private static void CaptureBakeFailure(string message, string stackTrace, LogType type)
    {
        if (!SessionState.GetBool(PendingKey, false)) return;
        // Preserve native baker failures instead of replacing them with a generic 'no lightmaps' message.
        if (message.IndexOf("Light baking failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
            message.IndexOf("LightBaker process failed", StringComparison.OrdinalIgnoreCase) >= 0)
            SessionState.SetString(FailureKey, message);
    }

    private static void BakeCancelled()
    {
        if (!SessionState.GetBool(PendingKey, false)) return;
        SessionState.SetBool(PendingKey, false);
        stoppedSince = -1;
        string failure = SessionState.GetString(FailureKey, "");
        Status(string.IsNullOrEmpty(failure) ? "CANCELADO: el horneado no se completo." : "ERROR: " + failure);
    }

    private static void MonitorBake()
    {
        if (!checkedPreviousStatus)
        {
            checkedPreviousStatus = true;
            if (!SessionState.GetBool(PendingKey, false) && !Lightmapping.isRunning && File.Exists(StatusPath))
            {
                string previous = File.ReadAllText(StatusPath);
                if (previous.Split('\n').Skip(1).Any(line => line.StartsWith("HORNEANDO:", StringComparison.Ordinal)))
                    Status("INTERRUMPIDO: el estado anterior decia HORNEANDO, pero Unity no tiene un horneado activo. No hay exito confirmado.");
            }
        }
        if (!SessionState.GetBool(PendingKey, false)) return;
        if (Lightmapping.isRunning)
        {
            stoppedSince = -1;
            return;
        }
        // Allow completion/import callbacks to run before reporting an interrupted job.
        if (stoppedSince < 0) stoppedSince = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - stoppedSince < 5) return;
        SessionState.SetBool(PendingKey, false);
        string failure = SessionState.GetString(FailureKey, "");
        Status(string.IsNullOrEmpty(failure)
            ? "INTERRUMPIDO: Unity detuvo el horneado sin confirmar su finalizacion. Revisar consola y volver a intentar."
            : "ERROR: " + failure);
    }

    [MenuItem("Tools/Videojuego/Iluminacion/Diagnosticar estado del horneado")]
    public static void Diagnosticar()
    {
        int maps = LightmapSettings.lightmaps.Count(m => m != null && m.lightmapColor != null);
        int probes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
        Debug.Log("TIENDA_GI_DIAGNOSTICO: activo=" + Lightmapping.isRunning +
            "; progreso=" + Lightmapping.buildProgress.ToString("P0") + "; lightmaps=" + maps + "; probes=" + probes +
            "; ultimo fallo=" + SessionState.GetString(FailureKey, "ninguno registrado en esta sesion"));
        EditorApplication.ExecuteMenuItem("Window/Rendering/Lighting");
    }

    [MenuItem("Tools/Videojuego/Iluminacion/Preparar tienda sin hornear")]
    public static void Preparar()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            throw new InvalidOperationException("Preparar la iluminacion fuera de Play y sin otro horneado activo.");
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Abrir TiendaFinal antes de preparar la tienda.");
        if (SceneManager.sceneCount != 1)
            throw new InvalidOperationException("Mantener solo TiendaFinal abierta para no hornear escenas aditivas por accidente.");
        var lights = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true))
            .Where(l => l.name.StartsWith("LuzTienda", StringComparison.Ordinal)).ToArray();
        if (lights.Length == 0) throw new InvalidOperationException("No se encontraron las luces LuzTienda.");

        // Model UV2 is needed for a separate, non-overlapping lightmap atlas.
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        if (importer == null) throw new InvalidOperationException("No se encontro el importador del modelo " + ModelPath);
        if (!importer.generateSecondaryUV)
        {
            importer.generateSecondaryUV = true;
            importer.SaveAndReimport();
        }

        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
        if (settings == null)
        {
            settings = new LightingSettings { name = "TiendaGI" };
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        // Unity 6000.5 no longer exposes the old m_GIWorkflowMode serialized field.
        // Auto Generate was removed; manual baking is started explicitly by BakeAsync below.
        settings.bakedGI = true;
        settings.realtimeGI = false;
        // Keep the CPU/GPU backend selected by the user in the Lighting window.
        settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
        settings.directionalityMode = LightmapsMode.CombinedDirectional;
        settings.lightmapResolution = 16;
        settings.lightmapMaxSize = 2048;
        settings.lightmapPadding = 4;
        settings.directSampleCount = 32;
        settings.indirectSampleCount = 256;
        settings.environmentSampleCount = 128;
        settings.minBounces = 2;
        settings.maxBounces = 4;
        settings.indirectScale = 1;
        settings.albedoBoost = 1;
        settings.ao = false;
        settings.lightProbeSampleCountMultiplier = 2;
        Lightmapping.lightingSettings = settings;
        EditorUtility.SetDirty(settings);

        Bounds room = new Bounds(lights[0].transform.position, Vector3.zero);
        foreach (var light in lights)
        {
            room.Encapsulate(light.transform.position);
            Undo.RecordObject(light, "Preparar luces mixtas tienda");
            light.lightmapBakeType = LightmapBakeType.Mixed;
            PrefabUtility.RecordPrefabInstancePropertyModifications(light);
        }
        room.Expand(new Vector3(6, 6, 7));
        room.center += Vector3.down * 1.5f;
        int geometry = 0;
        foreach (var renderer in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
        {
            // Unpack conserva la malla importada aunque se pierda el vínculo con el prefab.
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null ||
                AssetDatabase.GetAssetPath(filter.sharedMesh) != ModelPath) continue;
            bool moving = renderer.GetComponentInParent<Rigidbody>() != null ||
                renderer.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0 &&
                renderer.name.IndexOf("frame", StringComparison.OrdinalIgnoreCase) < 0;
            bool glass = renderer.sharedMaterials.Any(m => m != null &&
                (m.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 || m.name == "VidrioTienda"));
            // Keep moving doors, transparent panes and distant outdoor geometry out of the bake.
            bool contribute = !moving && !glass && room.Intersects(renderer.bounds) &&
                Mathf.Max(renderer.bounds.size.x, renderer.bounds.size.z) < 60;
            var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
            var updated = contribute ? flags | StaticEditorFlags.ContributeGI : flags & ~StaticEditorFlags.ContributeGI;
            if (flags != updated)
            {
                Undo.RecordObject(renderer.gameObject, "Preparar geometria GI tienda");
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, updated);
            }
            if (!contribute) continue;
            Undo.RecordObject(renderer, "Preparar lightmaps tienda");
            renderer.receiveGI = ReceiveGI.Lightmaps;
            renderer.scaleInLightmap = 1;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            geometry++;
        }
        if (geometry == 0) throw new InvalidOperationException("No se encontro geometria estatica de la tienda para hornear.");
        foreach (var light in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)))
            if (light.name.StartsWith("Relleno interior", StringComparison.Ordinal))
            {
                Undo.RecordObject(light, "Desactivar relleno provisional");
                light.enabled = false;
            }
        BuildProbes(lights);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("No se pudo guardar la escena preparada.");
        AssetDatabase.SaveAssets();
        Status("PREPARADO: " + geometry + " superficies GI, " + lights.Length + " luces mixtas y probes para moviles. Falta completar Bake.");
    }

    private static void BuildProbes(Light[] lights)
    {
        var parent = lights[0].transform.parent;
        if (parent == null) throw new InvalidOperationException("Las luces de la tienda deben compartir un objeto padre.");
        var existing = parent != null ? parent.Find(ProbeName) : null;
        var go = existing != null ? existing.gameObject : new GameObject(ProbeName);
        if (existing == null)
        {
            Undo.RegisterCreatedObjectUndo(go, "Crear probes GI tienda");
            go.transform.SetParent(parent, false);
        }
        var group = go.GetComponent<LightProbeGroup>();
        if (group == null) group = Undo.AddComponent<LightProbeGroup>(go);
        Undo.RecordObject(group, "Distribuir probes GI tienda");
        // Three heights through the aisles. Keep the grid inside the shop, away from the exterior.
        var positions = new System.Collections.Generic.List<Vector3>();
        for (int x = 0; x < 5; x++)
            for (int z = 0; z < 6; z++)
                foreach (float y in new[] { -0.6f, 0.55f, 1.65f })
                    positions.Add(go.transform.InverseTransformPoint(parent.TransformPoint(
                        new Vector3(Mathf.Lerp(-5.8f, 2.1f, x / 4f), y, Mathf.Lerp(-10.8f, -1.6f, z / 5f)))));
        // Checkout / annex uses the same light rig but sits outside the main aisle grid.
        foreach (float z in new[] { -6f, -4f })
            foreach (float x in new[] { 5.5f, 8f })
                foreach (float y in new[] { -0.6f, 0.55f, 1.65f })
                    positions.Add(go.transform.InverseTransformPoint(parent.TransformPoint(new Vector3(x, y, z))));
        Physics.SyncTransforms();
        int geometryMask = ~((1 << 8) | (1 << 9));
        var validPositions = positions.Where(p => !Physics.CheckSphere(go.transform.TransformPoint(p),
            0.12f, geometryMask, QueryTriggerInteraction.Ignore)).ToArray();
        if (validPositions.Length < 8)
            throw new InvalidOperationException("No hay suficientes posiciones libres para los probes del local.");
        group.probePositions = validPositions;
    }

    private static void BakeCompleted()
    {
        if (!SessionState.GetBool(PendingKey, false)) return;
        SessionState.SetBool(PendingKey, false);
        string failure = SessionState.GetString(FailureKey, "");
        if (!string.IsNullOrEmpty(failure))
        {
            Status("ERROR: " + failure);
            return;
        }
        int maps = LightmapSettings.lightmaps.Count(m => m != null && m.lightmapColor != null);
        int probes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
        if (maps == 0 || probes == 0)
        {
            Status("ERROR: horneado finalizado sin lightmaps o sin probes. Revisar Lighting y consola.");
            return;
        }
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Status("ERROR: TiendaFinal no esta cargada para verificar el resultado.");
            return;
        }
        int surfaces = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
            .Count(r => (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) != 0 &&
                r.lightmapIndex >= 0 && r.lightmapIndex < maps);
        if (surfaces == 0)
        {
            Status("ERROR: hay datos de iluminacion, pero ninguna superficie tiene lightmap asignado.");
            return;
        }
        if (!EditorSceneManager.SaveScene(scene))
        {
            Status("ERROR: se genero la iluminacion pero no se pudo guardar la escena.");
            return;
        }
        AssetDatabase.SaveAssets();
        Status("COMPLETADO: " + maps + " lightmaps, " + surfaces + " superficies y " + probes +
            " probes horneados. Pendiente revision visual.");
    }
}
