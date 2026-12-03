using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Light))]
public class IluminacionSegunCielo : MonoBehaviour
{
    [Serializable]
    private struct Perfil
    {
        public Material cielo;
        public Color colorLuz;
        [Min(0f)] public float intensidad;
        [Range(0f, 90f)] public float elevacion;
        [Range(0f, 360f)] public float giro;
        public Color ambiente;
    }

    [SerializeField] private Perfil[] perfiles = Array.Empty<Perfil>();

    private static readonly int RotacionCielo = Shader.PropertyToID("_Rotation");
    private Light luz;
    private Material cieloAnterior;
    private float rotacionAnterior;
    private bool pendiente;

    private void OnEnable()
    {
        luz = GetComponent<Light>();
        pendiente = true;
    }

    private void OnValidate() => pendiente = true;

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Videojuego/Iluminacion/Mostrar iluminacion segun cielo")]
    private static void MostrarEnInspector()
    {
        Light luna = RenderSettings.sun;
        if (luna == null || luna.gameObject.scene.path != "Assets/Final/Escenas/TiendaFinal.unity") return;
        if (!luna.TryGetComponent<IluminacionSegunCielo>(out _))
            UnityEditor.Undo.AddComponent<IluminacionSegunCielo>(luna.gameObject);
        UnityEditor.Selection.activeGameObject = luna.gameObject;
        UnityEditor.EditorGUIUtility.PingObject(luna.gameObject);
    }

    private void Reset()
    {
        perfiles = new[]
        {
            CrearPerfil("Full_Moon_Night", new Color32(180, 190, 220, 255), 0.012f, 34.64f, 59.67f, Color.black),
            CrearPerfil("Blood_Moon", new Color(1f, 0.24f, 0.13f), 0.023f, 28.05f, 110f, Color.black),
            CrearPerfil("Silent_Fog", new Color(0.75f, 0.8f, 0.84f), 0.009f, 73f, 205f, new Color(0.018f, 0.021f, 0.024f)),
            CrearPerfil("Sunset_Orange", new Color(1f, 0.62f, 0.33f), 0.19f, 3.16f, 270f, new Color(0.012f, 0.008f, 0.013f))
        };
        pendiente = true;
    }

    private static Perfil CrearPerfil(string nombre, Color luz, float intensidad, float elevacion, float giro, Color ambiente)
    {
        return new Perfil
        {
            cielo = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/Final/Arte/Materiales/Cielos/{nombre}.mat"),
            colorLuz = luz,
            intensidad = intensidad,
            elevacion = elevacion,
            giro = giro,
            ambiente = ambiente
        };
    }
#endif

    private void Update()
    {
        if (gameObject.scene != SceneManager.GetActiveScene())
        {
            pendiente = true;
            return;
        }

        Material cielo = RenderSettings.skybox;
        float rotacion = cielo != null && cielo.HasProperty(RotacionCielo) ? cielo.GetFloat(RotacionCielo) : 0f;
        if (!pendiente && cielo == cieloAnterior && rotacion == rotacionAnterior) return;
        pendiente = false;
        cieloAnterior = cielo;
        rotacionAnterior = rotacion;
        if (cielo == null) return;

        foreach (Perfil perfil in perfiles)
        {
            if (perfil.cielo != cielo) continue;
            luz.color = perfil.colorLuz;
            luz.intensity = perfil.intensidad;
            // El shader panorámico gira su geometría en sentido opuesto al yaw de Unity.
            transform.rotation = Quaternion.Euler(perfil.elevacion, perfil.giro - rotacion, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = perfil.ambiente;
            break;
        }
    }
}
