using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PuntoControlHarold : MonoBehaviour
{
    [SerializeField] private ControladorAccesoHarold acceso;
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private PersecucionHarold persecucion;
    [SerializeField] private GuionNivelHarold guion;
    [SerializeField] private VidaJugador vida;
    [SerializeField] private ControladorAcciones acciones;
    [SerializeField] private Collider[] pisos;
    [SerializeField, Min(0.1f)] private float distanciaCaida = 2f;

    [SerializeField] private bool depurarCaidas = true;
    private float alturaPiso;
    private float limiteCaida;
    private bool cayendoBajoElPiso;
    private float siguienteRegistroCaida;

    private CharacterController cuerpo;
    private PlayerMovement movimiento;
    private JugadorRecolectorHarold recolector;
    private ControladorEquipamiento equipamiento;
    private EntradaInventario tarjetaGuardada;
    private Camara camara;
    private Vector3 posicionGuardada;
    private Quaternion rotacionGuardada;
    private float inclinacionGuardada;
    private bool guardado;
    private bool reapareciendo;
    private CanvasGroup pantalla;
    private Text tituloPantalla;
    private Text subtituloPantalla;

    private void Awake()
    {
        if (vida == null || acceso == null || energia == null || persecucion == null || guion == null ||
            acciones == null || !vida.TryGetComponent(out cuerpo) || !vida.TryGetComponent(out movimiento) ||
            !vida.TryGetComponent(out recolector) || !vida.TryGetComponent(out equipamiento))
        {
            Debug.LogError("Faltan referencias en PuntoControlHarold.", this);
            enabled = false;
            return;
        }

        camara = vida.GetComponentInChildren<Camara>(true);
        acceso.AntesDeAbrir += GuardarPuntoControl;
        vida.VidaCambiada += ComprobarDerrota;
    }

    private void Start()
    {
        alturaPiso = float.PositiveInfinity;
        int referenciasValidas = 0;
        if (pisos != null)
        {
            foreach (Collider piso in pisos)
            {
                if (piso == null || !piso.enabled || !piso.gameObject.activeInHierarchy)
                    continue;

                alturaPiso = Mathf.Min(alturaPiso, piso.bounds.max.y);
                referenciasValidas++;
            }
        }

        if (referenciasValidas == 0)
        {
            alturaPiso = cuerpo.bounds.min.y;
            Debug.LogWarning("[Caída Harold] No hay pisos activos enlazados. Se usa la altura inicial de los pies.", this);
        }

        limiteCaida = alturaPiso - distanciaCaida;
        if (depurarCaidas)
        {
            Debug.Log($"[Caída Harold] Detector activo. Pisos: {referenciasValidas}. " +
                $"Piso Y={alturaPiso:F2}. Límite de los pies Y={limiteCaida:F2}.", this);
        }
    }

    private void LateUpdate()
    {
        if (reapareciendo || !cuerpo.enabled)
            return;

        float alturaPies = cuerpo.bounds.min.y;
        if (alturaPies <= limiteCaida)
        {
            if (depurarCaidas)
                Debug.Log($"[Caída Harold] Límite cruzado. Pies Y={alturaPies:F2}. Destino: " +
                    (guardado ? "último punto de control." : "inicio del nivel."), this);

            cayendoBajoElPiso = false;
            MostrarDerrota("TE PERDISTE EN LA OBSCURIDAD");
            return;
        }

        if (!depurarCaidas)
            return;

        if (alturaPies < alturaPiso - 0.15f)
        {
            if (!cayendoBajoElPiso || Time.unscaledTime >= siguienteRegistroCaida)
            {
                cayendoBajoElPiso = true;
                siguienteRegistroCaida = Time.unscaledTime + 1f;
                Debug.Log($"[Caída Harold] Pies Y={alturaPies:F2}, límite Y={limiteCaida:F2}, " +
                    $"en suelo={cuerpo.isGrounded}, posición={cuerpo.transform.position}.", this);
            }
        }
        else
        {
            cayendoBajoElPiso = false;
        }
    }

    public void GuardarPuntoControl()
    {
        posicionGuardada = cuerpo.transform.position;
        rotacionGuardada = cuerpo.transform.rotation;
        inclinacionGuardada = camara != null ? Mathf.DeltaAngle(0f, camara.transform.localEulerAngles.x) : 0f;
        tarjetaGuardada = equipamiento.ObjetoEquipado;
        guardado = true;
    }

    private void ComprobarDerrota(float actual, float maxima)
    {
        if (actual <= 0f)
            MostrarDerrota("NO PUDISTE ESCAPAR DEL MONSTRUO");
    }

    private void MostrarDerrota(string titulo)
    {
        if (reapareciendo)
            return;

        reapareciendo = true;
        StartCoroutine(Reaparecer(titulo));
    }

    private IEnumerator Reaparecer(string titulo)
    {
        if (pantalla == null)
            CrearPantalla();

        tituloPantalla.text = titulo;
        subtituloPantalla.text = guardado ? "Volviendo al punto de control…" : "Volviendo al inicio…";
        pantalla.gameObject.SetActive(true);
        pantalla.alpha = 1f;
        persecucion.DetenerAcecho();
        energia.enabled = false;
        guion.OcultarDialogo();
        acciones.enabled = false;
        equipamiento.enabled = false;

        // El susto restaura sus controles al destruirse. Bloquearlos después de ese paso.
        yield return null;
        movimiento.enabled = false;
        recolector.enabled = false;
        if (camara != null) camara.enabled = false;

        yield return new WaitForSecondsRealtime(2.5f);

        if (!guardado)
        {
            yield return SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
            yield break;
        }

        acceso.RestaurarPuertasCerradas();
        energia.RestaurarAntesDeLasCorredizas();
        recolector.ReiniciarIntentosSalida();
        cuerpo.enabled = false;
        cuerpo.transform.SetPositionAndRotation(posicionGuardada, rotacionGuardada);
        cuerpo.enabled = true;
        if (camara != null) camara.SincronizarRotacionVertical(inclinacionGuardada);
        movimiento.ReiniciarVelocidadVertical();
        movimiento.RestaurarEstaminaCompleta();
        vida.Curar(vida.VidaMaxima);

        const float duracionFundido = 0.4f;
        float tiempo = 0f;
        while (tiempo < duracionFundido)
        {
            tiempo += Time.unscaledDeltaTime;
            pantalla.alpha = 1f - Mathf.Clamp01(tiempo / duracionFundido);
            yield return null;
        }

        pantalla.gameObject.SetActive(false);
        if (camara != null) camara.enabled = true;
        movimiento.enabled = true;
        recolector.enabled = true;
        equipamiento.enabled = true;
        equipamiento.Equipar(tarjetaGuardada);
        acciones.enabled = true;
        energia.enabled = true;
        persecucion.ReiniciarEspera();
        reapareciendo = false;
    }

    private void CrearPantalla()
    {
        var objeto = new GameObject("Pantalla de derrota", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        objeto.transform.SetParent(transform, false);
        Canvas canvas = objeto.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1100;
        CanvasScaler escala = objeto.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 0.5f;
        pantalla = objeto.GetComponent<CanvasGroup>();

        var fondo = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
        fondo.transform.SetParent(objeto.transform, false);
        var rectFondo = (RectTransform)fondo.transform;
        rectFondo.anchorMin = Vector2.zero;
        rectFondo.anchorMax = Vector2.one;
        rectFondo.offsetMin = rectFondo.offsetMax = Vector2.zero;
        fondo.GetComponent<Image>().color = Color.black;

        tituloPantalla = CrearTexto(objeto.transform, 52, 32f);
        subtituloPantalla = CrearTexto(objeto.transform, 28, -42f);
    }

    private static Text CrearTexto(Transform padre, int tamano, float y)
    {
        var objeto = new GameObject("Mensaje", typeof(RectTransform), typeof(Text));
        objeto.transform.SetParent(padre, false);
        var rect = (RectTransform)objeto.transform;
        rect.anchorMin = new Vector2(0.08f, 0.5f);
        rect.anchorMax = new Vector2(0.92f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(0f, 72f);
        Text texto = objeto.GetComponent<Text>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.fontSize = tamano;
        texto.resizeTextForBestFit = true;
        texto.resizeTextMinSize = 18;
        texto.resizeTextMaxSize = tamano;
        texto.fontStyle = FontStyle.Bold;
        texto.alignment = TextAnchor.MiddleCenter;
        return texto;
    }

    private void OnDestroy()
    {
        if (acceso != null) acceso.AntesDeAbrir -= GuardarPuntoControl;
        if (vida != null) vida.VidaCambiada -= ComprobarDerrota;
    }
}
