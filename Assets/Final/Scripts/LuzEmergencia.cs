using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Luz de emergencia del bunker: rojo tenue alimentado por baterías, con un vaivén lento y
// cortes irregulares. Cuando vuelve la energía pasa a luz normal con un arranque tartamudo.
// RestaurarTodas() enciende todas en cascada desde un punto (por ejemplo el generador).
public class LuzEmergencia : MonoBehaviour
{
    public enum Estado { Emergencia, Estable, Normal, Apagada }

    private static readonly List<LuzEmergencia> Todas = new List<LuzEmergencia>();
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    public Light luz;
    [Tooltip("Vidrio de la lámpara: su emisión sigue a la luz.")]
    public Renderer[] brillos;
    public Estado estadoInicial = Estado.Emergencia;

    [Header("Emergencia")]
    public Color colorEmergencia = new Color(1f, 0.07f, 0.04f);
    [Min(0f)] public float intensidadEmergencia = 0.9f;
    [Range(0f, 0.5f)] public float vaiven = 0.15f;
    [Tooltip("Segundos (mín, máx) entre ráfagas de parpadeo.")]
    public Vector2 pausaEntreCortes = new Vector2(2.5f, 8f);

    [Header("Energía restaurada (estable: mismo color, sin parpadeo)")]
    [Min(0f)] public float intensidadEstable = 1f;

    [Header("Luz normal (opcional)")]
    public Color colorNormal = new Color(1f, 0.9f, 0.78f);
    [Min(0f)] public float intensidadNormal = 2.2f;
    [Min(0f)] public float emisionVidrio = 2.5f;

    private MaterialPropertyBlock bloque;
    private Estado estado;
    private float semilla;
    private float corte = 1f;
    private Coroutine rutina;

    public Estado EstadoActual => estado;

    void OnEnable() => Todas.Add(this);
    void OnDisable() => Todas.Remove(this);

    void Awake()
    {
        bloque = new MaterialPropertyBlock();
        semilla = Random.value * 50f;
        estado = estadoInicial;
    }

    void Start()
    {
        if (estado == Estado.Emergencia) rutina = StartCoroutine(Cortes());
    }

    void Update()
    {
        Color color = estado == Estado.Normal ? colorNormal : colorEmergencia;
        float intensidad = 0f;
        if (estado == Estado.Emergencia)
        {
            float lento = (Mathf.PerlinNoise(Time.time * 0.6f + semilla, 0.3f) - 0.5f) * 2f * vaiven;
            intensidad = intensidadEmergencia * (1f + lento) * corte;
        }
        else if (estado == Estado.Estable)
        {
            intensidad = intensidadEstable * corte;
        }
        else if (estado == Estado.Normal)
        {
            intensidad = intensidadNormal * corte;
        }
        Aplicar(color, intensidad);
    }

    // Ráfagas de 2 a 5 parpadeos rápidos separadas por pausas largas e irregulares.
    private IEnumerator Cortes()
    {
        while (estado == Estado.Emergencia)
        {
            corte = 1f;
            yield return new WaitForSeconds(Random.Range(pausaEntreCortes.x, pausaEntreCortes.y));
            int parpadeos = Random.Range(2, 6);
            for (int i = 0; i < parpadeos && estado == Estado.Emergencia; i++)
            {
                corte = Random.Range(0f, 0.25f);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
                corte = Random.Range(0.6f, 1f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.2f));
            }
        }
    }

    public void Restaurar(float retraso = 0f)
    {
        if (rutina != null) StopCoroutine(rutina);
        rutina = StartCoroutine(Arranque(retraso, Estado.Normal));
    }

    // Vuelve la energía: la luz deja de parpadear pero conserva su color.
    public void Estabilizar(float retraso = 0f)
    {
        if (rutina != null) StopCoroutine(rutina);
        rutina = StartCoroutine(Arranque(retraso, Estado.Estable));
    }

    public void Apagar()
    {
        if (rutina != null) StopCoroutine(rutina);
        estado = Estado.Apagada;
        corte = 0f;
    }

    public void VolverAEmergencia()
    {
        if (rutina != null) StopCoroutine(rutina);
        estado = Estado.Emergencia;
        rutina = StartCoroutine(Cortes());
    }

    private IEnumerator Arranque(float retraso, Estado destino)
    {
        yield return new WaitForSeconds(retraso);
        estado = destino;
        // Arranque tartamudo de fluorescente.
        float[] pasos = { 0.7f, 0f, 0.3f, 0f, 1f, 0.2f, 1f };
        foreach (float p in pasos)
        {
            corte = p;
            yield return new WaitForSeconds(Random.Range(0.04f, 0.11f));
        }
        corte = 1f;
        rutina = null;
    }

    // Estabiliza todas las luces en cascada según su distancia al origen.
    public static void EstabilizarTodas(Vector3 origen, float segundosPorMetro = 0.12f)
    {
        foreach (var l in Todas)
            if (l != null) l.Estabilizar(Vector3.Distance(origen, l.transform.position) * segundosPorMetro);
    }

    // Enciende todas las luces en cascada según su distancia al origen.
    public static void RestaurarTodas(Vector3 origen, float segundosPorMetro = 0.12f)
    {
        foreach (var l in Todas)
            if (l != null) l.Restaurar(Vector3.Distance(origen, l.transform.position) * segundosPorMetro);
    }

    private void Aplicar(Color color, float intensidad)
    {
        if (luz != null)
        {
            luz.color = color;
            luz.intensity = intensidad;
            luz.enabled = intensidad > 0.001f;
        }
        if (brillos == null) return;
        float referencia = estado == Estado.Normal ? intensidadNormal : Mathf.Max(intensidadEmergencia, 0.01f);
        // La estable usa la referencia de emergencia: el vidrio brilla igual pero sin cortes.
        float k = intensidad / referencia * (estado == Estado.Normal ? emisionVidrio : 1.2f);
        bloque.SetColor(EmissionColor, color * k);
        bloque.SetColor(BaseColor, Color.Lerp(color, Color.white, 0.2f));
        foreach (var r in brillos)
            if (r != null) r.SetPropertyBlock(bloque);
    }
}
