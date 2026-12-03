using UnityEngine;

// Farol de aceite: la llama titila suavemente (luz y brillo del vidrio) y se puede
// apagar o encender con un fundido, por ejemplo cuando el jugador recoge la llave.
public class LamparaAceite : MonoBehaviour
{
    public Light luz;
    [Tooltip("Vidrio y llama: su emisión sigue al titileo de la luz.")]
    public Renderer[] brillos;
    [ColorUsage(false, true)] public Color emisionBase = new Color(1.2f, 0.55f, 0.18f);
    [Min(0f)] public float intensidadBase = 2f;
    [Range(0f, 0.5f)] public float titileo = 0.08f;
    [Min(0.1f)] public float velocidadTitileo = 5f;
    [Min(0.05f)] public float duracionFundido = 1.2f;
    public bool encendidaAlInicio = true;

    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock bloque;
    private float semilla;
    private float nivel;
    private float nivelObjetivo;

    public bool Encendida => nivelObjetivo > 0f;

    void Awake()
    {
        bloque = new MaterialPropertyBlock();
        semilla = Random.value * 100f;
        nivel = nivelObjetivo = encendidaAlInicio ? 1f : 0f;
        Aplicar(1f);
    }

    public void Encender() => nivelObjetivo = 1f;
    public void Apagar() => nivelObjetivo = 0f;

    void Update()
    {
        nivel = Mathf.MoveTowards(nivel, nivelObjetivo, Time.deltaTime / duracionFundido);
        // Dos frecuencias de ruido: un vaivén lento y un temblor rápido muy leve.
        float t = Time.time * velocidadTitileo + semilla;
        float ruido = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f * 0.7f
                    + (Mathf.PerlinNoise(t * 3.1f, 1.91f) - 0.5f) * 2f * 0.3f;
        Aplicar(1f + ruido * titileo);
    }

    private void Aplicar(float factor)
    {
        float k = nivel * factor;
        if (luz != null)
        {
            luz.intensity = intensidadBase * k;
            luz.enabled = nivel > 0.001f;
        }
        if (brillos == null) return;
        bloque.SetColor(EmissionColor, emisionBase * k);
        foreach (var r in brillos)
            if (r != null) r.SetPropertyBlock(bloque);
    }
}
