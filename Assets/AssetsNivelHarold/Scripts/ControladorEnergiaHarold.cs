using System.Collections.Generic;
using Mundo1.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ControladorEnergiaHarold : MonoBehaviour
{
    [SerializeField] private AudioClip sonidoReparacion;
    [SerializeField] private AudioClip sonidoInterruptor;
    private AudioSource audioReparacion;

    private const string TareaInicial = "restablecer_energia";
    private const string TareaSegundoApagon = "energia_persecucion";
    private string TareaReparar => segundoApagon ? TareaSegundoApagon : TareaInicial;

    [SerializeField] private Transform[] puntosEnergia;
    [SerializeField] private ControlLuces iluminacion;
    [SerializeField] private InventarioJugador inventario;
    [SerializeField] private ControladorEquipamiento equipamiento;
    [SerializeField] private DefinicionObjeto cajaHerramientas;
    [SerializeField] private GuionNivelHarold guion;
    [SerializeField] private HUDTareasMundo1 hud;
    [SerializeField] private Slider modeloBarra;
    [SerializeField, Min(0.5f)] private float distanciaInteraccion = 2.5f;
    [SerializeField, Min(0.1f)] private float duracionReparacion = 5f;

    public IReadOnlyList<Transform> PuntosEnergia => puntosEnergia;
    public bool EnergiaRestablecida => energiaRestablecida;

    private readonly List<Light> lucesApagadas = new();
    private readonly HashSet<Transform> puntosVisitados = new();
    private readonly HashSet<Transform> puntosReparados = new();
    private const string TareaCortar = "cortar_fuentes_energia";
    private readonly HashSet<Transform> fuentesCortadas = new();
    private bool sabotajeIniciado;
    public bool SegundoAcechoActivo { get; private set; }
    private bool segundoApagon;
    private Transform primerPuntoReparado;
    private EsconditeHarold escondite;
    private Transform puntoEnReparacion;
    private EntradaInventario herramientaEnUso;
    private float tiempoReparando;
    private bool energiaRestablecida;
    private bool apagonActivo;
    private GameObject panelReparacion;
    private Text textoReparacion;
    private Slider progreso;

    private void Awake()
    {
        if (sonidoInterruptor == null)
            sonidoInterruptor = Resources.Load<AudioClip>("AudioHarold/sonido_apagar_switch");
    }

    private void Start()
    {
        var referenciasFaltantes = new List<string>();
        if (puntosEnergia == null || puntosEnergia.Length == 0) referenciasFaltantes.Add(nameof(puntosEnergia));
        else
        {
            for (int i = 0; i < puntosEnergia.Length; i++)
            {
                if (puntosEnergia[i] == null) referenciasFaltantes.Add($"{nameof(puntosEnergia)}[{i}]");
            }
        }
        if (iluminacion == null) referenciasFaltantes.Add(nameof(iluminacion));
        if (inventario == null) referenciasFaltantes.Add(nameof(inventario));
        if (equipamiento == null) referenciasFaltantes.Add(nameof(equipamiento));
        if (cajaHerramientas == null) referenciasFaltantes.Add(nameof(cajaHerramientas));
        if (guion == null) referenciasFaltantes.Add(nameof(guion));
        if (hud == null) referenciasFaltantes.Add(nameof(hud));
        if (modeloBarra == null) referenciasFaltantes.Add(nameof(modeloBarra));

        if (referenciasFaltantes.Count > 0)
        {
            Debug.LogError($"Faltan referencias en {nameof(ControladorEnergiaHarold)}: {string.Join(", ", referenciasFaltantes)}.", this);
            enabled = false;
            return;
        }

        escondite = equipamiento.GetComponent<EsconditeHarold>();
        ConstruirPanel();
        ApagarIluminacion();
    }

    public bool IniciarSegundoApagon()
    {
        if (!isActiveAndEnabled || !energiaRestablecida || segundoApagon)
            return false;

        segundoApagon = true;
        energiaRestablecida = false;
        puntosVisitados.Clear();
        ApagarIluminacion();
        hud.EstablecerTarea(TareaReparar, "Repara un punto de energía pendiente");
        return true;
    }

    public bool PuntoDisponible(Transform punto) =>
        !energiaRestablecida && !SegundoAcechoActivo && punto != null && !puntosReparados.Contains(punto);

    private void ApagarIluminacion()
    {
        lucesApagadas.Clear();
        foreach (Light luz in FindObjectsByType<Light>())
        {
            if (luz.enabled && luz.gameObject.scene == gameObject.scene &&
                !iluminacion.EsLuzIntermitente(luz) &&
                !luz.transform.IsChildOf(equipamiento.transform))
            {
                lucesApagadas.Add(luz);
                luz.enabled = false;
            }
        }

        iluminacion.ApagarLuces();
        apagonActivo = true;
    }

    public bool PuedeCortar(Transform punto) => sabotajeIniciado && energiaRestablecida &&
        punto != null && !fuentesCortadas.Contains(punto);

    private void ActualizarSabotaje()
    {
        if (SegundoAcechoActivo)
            return;

        if (!sabotajeIniciado)
        {
            foreach (EntradaInventario entrada in inventario.Objetos)
            {
                if (entrada.idObjeto == "Llaves")
                {
                    sabotajeIniciado = true;
                    hud.EstablecerTarea(TareaCortar, "Desactiva las tres fuentes de energía");
                    guion.ReproducirDialogo(GuionNivelHarold.Momento.SabotajeDisponible);
                    break;
                }
            }
        }

        if (!sabotajeIniciado || (escondite != null && escondite.Oculto))
        {
            panelReparacion.SetActive(false);
            return;
        }

        Transform punto = BuscarPuntoCercano(true);
        panelReparacion.SetActive(punto != null);
        if (punto == null)
            return;

        progreso.gameObject.SetActive(false);
        textoReparacion.text = $"E  ·  Desactivar fuente ({fuentesCortadas.Count}/{puntosEnergia.Length})";
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        fuentesCortadas.Add(punto);
        if (sonidoInterruptor != null)
            AudioSource.PlayClipAtPoint(sonidoInterruptor, punto.position);
        if (fuentesCortadas.Count != puntosEnergia.Length)
            return;

        hud.MarcarTareaCompletada(TareaCortar);
        panelReparacion.SetActive(false);
        SegundoAcechoActivo = true;
        energiaRestablecida = false;
        ApagarIluminacion();
        guion.ReproducirDialogo(GuionNivelHarold.Momento.ApagonFinal);
    }

    private void Update()
    {
        if (SegundoAcechoActivo)
            return;

        if (energiaRestablecida)
        {
            if (segundoApagon)
                ActualizarSabotaje();
            return;
        }

        if (escondite != null && escondite.Oculto)
        {
            audioReparacion?.Stop();
            puntoEnReparacion = null;
            herramientaEnUso = null;
            panelReparacion.SetActive(false);
            return;
        }

        if (puntoEnReparacion != null)
        {
            if (!EstaAlAlcance(puntoEnReparacion) || equipamiento.ObjetoEquipado != herramientaEnUso)
            {
                audioReparacion?.Stop();
                puntoEnReparacion = null;
                herramientaEnUso = null;
                panelReparacion.SetActive(false);
                return;
            }

            tiempoReparando += Time.deltaTime;
            progreso.value = tiempoReparando / duracionReparacion;
            if (tiempoReparando >= duracionReparacion)
                CompletarReparacion();
            return;
        }

        Transform punto = BuscarPuntoCercano();
        panelReparacion.SetActive(punto != null);
        if (punto == null)
            return;

        if (!segundoApagon && puntosVisitados.Add(punto))
        {
            if (puntosVisitados.Count == 1)
            {
                hud.EstablecerTarea(TareaReparar, "Restablece la energía con la caja de herramientas");
                guion.ReproducirDialogo(GuionNivelHarold.Momento.PuntoDeEnergia);
            }
        }

        EntradaInventario herramienta = BuscarHerramienta();
        progreso.gameObject.SetActive(false);
        textoReparacion.text = herramienta == null
            ? "Necesitas una caja de herramientas"
            : "E  ·  Reparar energía";

        if (herramienta != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (equipamiento.ObjetoEquipado != herramienta)
                equipamiento.Equipar(herramienta);

            puntoEnReparacion = punto;
            herramientaEnUso = herramienta;
            tiempoReparando = 0f;
            progreso.value = 0f;
            progreso.gameObject.SetActive(true);
            textoReparacion.text = "Restableciendo energía…";
            ReproducirReparacion();
        }
    }

    private Transform BuscarPuntoCercano(bool cortar = false)
    {
        Transform cercano = null;
        float distanciaMinima = distanciaInteraccion * distanciaInteraccion;
        foreach (Transform punto in puntosEnergia)
        {
            if (!(cortar ? PuedeCortar(punto) : PuntoDisponible(punto)) || !punto.gameObject.activeInHierarchy)
                continue;

            float distancia = (equipamiento.transform.position - punto.position).sqrMagnitude;
            if (distancia <= distanciaMinima)
            {
                cercano = punto;
                distanciaMinima = distancia;
            }
        }
        return cercano;
    }

    private bool EstaAlAlcance(Transform punto) =>
        punto.gameObject.activeInHierarchy &&
        (equipamiento.transform.position - punto.position).sqrMagnitude <= distanciaInteraccion * distanciaInteraccion;

    private EntradaInventario BuscarHerramienta()
    {
        foreach (EntradaInventario entrada in inventario.Objetos)
        {
            if (entrada.definicion == cajaHerramientas)
                return entrada;
        }
        return null;
    }

    private void ReproducirReparacion()
    {
        if (sonidoReparacion == null)
            return;

        if (audioReparacion == null)
        {
            audioReparacion = gameObject.AddComponent<AudioSource>();
            audioReparacion.playOnAwake = false;
            audioReparacion.spatialBlend = 0f;
            audioReparacion.clip = sonidoReparacion;
            audioReparacion.loop = true;
        }

        audioReparacion.Play();
    }

    private void CompletarReparacion()
    {
        audioReparacion?.Stop();
        puntosReparados.Add(puntoEnReparacion);
        if (!segundoApagon) primerPuntoReparado = puntoEnReparacion;
        puntoEnReparacion = null;
        herramientaEnUso = null;
        energiaRestablecida = true;
        panelReparacion.SetActive(false);
        RestaurarIluminacion();
        hud.MarcarTareaCompletada(TareaReparar);
        guion.ReproducirDialogo(segundoApagon ? GuionNivelHarold.Momento.SegundaReparacion :
            GuionNivelHarold.Momento.PrimeraReparacion);
    }

    public void RestaurarAntesDeLasCorredizas()
    {
        audioReparacion?.Stop();
        puntoEnReparacion = null;
        herramientaEnUso = null;
        tiempoReparando = 0f;
        puntosVisitados.Clear();
        puntosReparados.Clear();
        if (primerPuntoReparado != null) puntosReparados.Add(primerPuntoReparado);
        segundoApagon = false;
        sabotajeIniciado = false;
        SegundoAcechoActivo = false;
        fuentesCortadas.Clear();
        hud.QuitarTarea(TareaCortar);
        energiaRestablecida = true;
        panelReparacion.SetActive(false);
        if (apagonActivo) RestaurarIluminacion();
        hud.QuitarTarea(TareaSegundoApagon);
    }

    private void RestaurarIluminacion()
    {
        foreach (Light luz in lucesApagadas)
        {
            if (luz != null)
                luz.enabled = true;
        }

        if (iluminacion != null)
            iluminacion.EncenderLuces();
        apagonActivo = false;
    }

    private void ConstruirPanel()
    {
        panelReparacion = new GameObject("HUD_ReparacionEnergia", typeof(RectTransform), typeof(Image));
        var panel = (RectTransform)panelReparacion.transform;
        panel.SetParent(hud.transform, false);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, -175f);
        panel.sizeDelta = new Vector2(420f, 76f);
        Image fondo = panelReparacion.GetComponent<Image>();
        fondo.color = new Color(0.04f, 0.07f, 0.05f, 0.88f);
        fondo.raycastTarget = false;

        var etiqueta = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        textoReparacion = etiqueta.GetComponent<Text>();
        textoReparacion.transform.SetParent(panel, false);
        textoReparacion.rectTransform.anchoredPosition = new Vector2(0f, 12f);
        textoReparacion.rectTransform.sizeDelta = new Vector2(400f, 36f);
        textoReparacion.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textoReparacion.fontSize = 23;
        textoReparacion.alignment = TextAnchor.MiddleCenter;
        textoReparacion.color = Color.white;
        textoReparacion.raycastTarget = false;

        progreso = Instantiate(modeloBarra, panel, false);
        progreso.name = "Progreso";
        var rectBarra = (RectTransform)progreso.transform;
        rectBarra.anchorMin = rectBarra.anchorMax = rectBarra.pivot = new Vector2(0.5f, 0.5f);
        rectBarra.anchoredPosition = new Vector2(0f, -19f);
        rectBarra.sizeDelta = new Vector2(370f, 25f);
        progreso.minValue = 0f;
        progreso.maxValue = 1f;
        progreso.wholeNumbers = false;
        progreso.value = 0f;
        progreso.gameObject.SetActive(false);
        panelReparacion.SetActive(false);
    }

    private void OnDisable() => audioReparacion?.Stop();

    private void OnDestroy()
    {
        if (apagonActivo)
            RestaurarIluminacion();
        if (panelReparacion != null)
            Destroy(panelReparacion);
    }
}
