using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Menú independiente del escenario de juego; reproduce música ambiental y relámpagos con trueno.</summary>
public sealed class MenuInicio : MonoBehaviour
{
    [SerializeField] private string primerEscenario = "Assets/Scenes/SampleScene.unity";
    [SerializeField] private string titulo = "Closing Time";
    [SerializeField, Range(0f, 1f)] private float intensidadParpadeo = 0.12f;

    [Header("Audio y Tormenta en Menú")]
    [SerializeField] private AudioClip musicaFondo;
    [SerializeField, Range(0f, 1f)] private float volumenMusica = 0.52f;
    [SerializeField] private AudioClip[] clipsTruenos;
    [SerializeField, Range(0f, 1f)] private float volumenTrueno = 0.85f;
    [SerializeField, Min(2f)] private float intervaloMinRelampago = 6.5f;
    [SerializeField, Min(3f)] private float intervaloMaxRelampago = 13.5f;

    private readonly Color marfil = new Color(0.86f, 0.85f, 0.79f);
    private readonly Color acento = new Color(0.65f, 0.26f, 0.22f);
    private GameObject inicio;
    private GameObject opcionesPanel;
    private GameObject creditos;
    private Button jugar;
    private Button regresar;
    private Button regresarOpciones;
    private System.Action refrescarOpcionesUI;
    private Text textoJugar;
    private Text textoTitulo;
    private Text estado;
    private Image sombra;
    private Image destelloRelampago;
    private AudioSource audioSourceMusica;
    private AudioSource audioSourceTrueno;
    private RawImage fondo;
    private RawImage grano;
    private Texture2D texturaGrano;
    private Texture2D texturaVineta;
    private Font fuente;
    private Font fuenteTerror;
    private bool cargando;
    private float siguienteParpadeo;
    private float finParpadeo;

    private void Awake()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fuenteTerror = Resources.Load<Font>("MainMenu/Creepster-Regular");
        CrearInterfaz();
        ConfigurarAudioYTormenta();
        siguienteParpadeo = Time.unscaledTime + 3f;
        StartCoroutine(RutinaRelampagosMenu());
    }

    private void Start() => EventSystem.current.SetSelectedGameObject(jugar.gameObject);

    private void Update()
    {
        float tiempo = Time.unscaledTime;
        if (tiempo >= siguienteParpadeo)
        {
            finParpadeo = tiempo + Random.Range(0.16f, 0.34f);
            siguienteParpadeo = tiempo + Random.Range(4f, 8f);
        }

        // Caídas breves de luz, sin destellos blancos ni interrupciones de los botones.
        float pulso = tiempo < finParpadeo ? Mathf.Abs(Mathf.Sin(tiempo * 43f)) : 0f;
        sombra.color = new Color(0f, 0f, 0f, 0.08f + pulso * intensidadParpadeo);
        textoTitulo.color = Color.Lerp(marfil, marfil * new Color(0.75f, 0.75f, 0.75f, 1f), pulso);
        fondo.rectTransform.localScale = Vector3.one * (1.035f + Mathf.Sin(tiempo * 0.16f) * 0.005f);
        grano.uvRect = new Rect(tiempo * 0.021f, tiempo * 0.017f, 8f, 5f);

        if (!cargando && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (creditos.activeSelf || (opcionesPanel != null && opcionesPanel.activeSelf))
                MostrarInicio();
        }
    }

    private void CrearInterfaz()
    {
        var canvasObject = new GameObject("Menú de inicio", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        RectTransform pantalla = canvasObject.GetComponent<RectTransform>();
        fondo = Elemento("Fondo IA", pantalla).gameObject.AddComponent<RawImage>();
        Estirar(fondo.rectTransform);
        fondo.texture = Resources.Load<Texture2D>("MainMenu/HorrorBackground");
        fondo.color = fondo.texture != null ? Color.white : new Color(0.07f, 0.08f, 0.07f);
        fondo.raycastTarget = false;
        if (fondo.texture != null)
        {
            var aspect = fondo.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = (float)fondo.texture.width / fondo.texture.height;
        }

        sombra = Placa("Luz intermitente", pantalla, Color.black);
        Estirar(sombra.rectTransform);
        destelloRelampago = Placa("Destello relámpago", pantalla, new Color(0.86f, 0.92f, 1f, 0f));
        Estirar(destelloRelampago.rectTransform);
        var vineta = Elemento("Viñeta", pantalla).gameObject.AddComponent<RawImage>();
        Estirar(vineta.rectTransform);
        texturaVineta = CrearVineta();
        vineta.texture = texturaVineta;
        vineta.raycastTarget = false;

        grano = Elemento("Grano de película", pantalla).gameObject.AddComponent<RawImage>();
        Estirar(grano.rectTransform);
        texturaGrano = CrearGrano();
        grano.texture = texturaGrano;
        grano.color = new Color(1f, 1f, 1f, 0.007f);
        grano.raycastTarget = false;

        var contenido = Elemento("Contenido", pantalla);
        contenido.anchorMin = contenido.anchorMax = new Vector2(0.075f, 0.5f);
        contenido.pivot = new Vector2(0f, 0.5f);
        contenido.sizeDelta = new Vector2(680f, 820f);

        inicio = Elemento("Inicio", contenido).gameObject;
        Estirar((RectTransform)inicio.transform);
        Etiqueta("Sección", inicio.transform, "01  /  INICIO", 17, new Vector2(0, -25), new Vector2(600, 30), acento);
        textoTitulo = Etiqueta("Título", inicio.transform, titulo, 96, new Vector2(-3, -85), new Vector2(670, 260), marfil, true);
        var linea = Placa("Línea de acento", inicio.transform, acento);
        Posicionar(linea.rectTransform, new Vector2(0, -345), new Vector2(64, 2));
        jugar = CrearBoton(inicio.transform, "Jugar", "JUGAR", -402f, Jugar);
        textoJugar = jugar.GetComponentInChildren<Text>();
        CrearBoton(inicio.transform, "Opciones", "OPCIONES", -486f, MostrarOpciones);
        CrearBoton(inicio.transform, "Créditos", "CRÉDITOS", -570f, MostrarCreditos);
        CrearBoton(inicio.transform, "Salir", "SALIR", -654f, Salir);
        estado = Etiqueta("Estado", inicio.transform, "", 18, new Vector2(0, -760), new Vector2(660, 45), marfil);

        CrearPanelOpciones(pantalla);

        creditos = Elemento("Créditos", contenido).gameObject;
        Estirar((RectTransform)creditos.transform);
        Etiqueta("Sección", creditos.transform, "02  /  EL EQUIPO", 17, new Vector2(0, -25), new Vector2(650, 30), acento);
        Etiqueta("Título créditos", creditos.transform, "CRÉDITOS", 90, new Vector2(-3, -105), new Vector2(670, 120), marfil, true);
        Etiqueta("Desarrolladores", creditos.transform, "DESARROLLADORES", 19, new Vector2(0, -290), new Vector2(650, 35), acento);
        string[] nombres = { "Angelo Ccama Condori", "Harold Huanca Ccasa", "Jose Leonardo Cruz Gonzales", "Jorge Salvador Rodrigo Chipa" };
        for (int i = 0; i < nombres.Length; i++)
            Etiqueta("Desarrollador " + (i + 1), creditos.transform, nombres[i], 29, new Vector2(0, -358 - i * 65), new Vector2(670, 45), marfil);
        regresar = CrearBoton(creditos.transform, "Regresar", "REGRESAR AL INICIO", -680f, MostrarInicio);
        creditos.SetActive(false);

        var pie = Etiqueta("Pie", pantalla, "EN DESARROLLO", 15, Vector2.zero, new Vector2(300, 30), new Color(0.52f, 0.53f, 0.48f));
        pie.rectTransform.anchorMin = pie.rectTransform.anchorMax = new Vector2(0.075f, 0f);
        pie.rectTransform.pivot = Vector2.zero;
        pie.rectTransform.anchoredPosition = new Vector2(0f, 30f);
    }

    public void MostrarOpciones()
    {
        if (cargando || opcionesPanel == null) return;
        inicio.SetActive(false);
        creditos.SetActive(false);
        refrescarOpcionesUI?.Invoke();
        opcionesPanel.SetActive(true);
        if (regresarOpciones != null) EventSystem.current.SetSelectedGameObject(regresarOpciones.gameObject);
    }

    public void MostrarCreditos()
    {
        if (cargando) return;
        inicio.SetActive(false);
        if (opcionesPanel != null) opcionesPanel.SetActive(false);
        creditos.SetActive(true);
        EventSystem.current.SetSelectedGameObject(regresar.gameObject);
    }

    public void MostrarInicio()
    {
        if (opcionesPanel != null && opcionesPanel.activeSelf)
        {
            ConfiguracionJuego.Guardar();
            opcionesPanel.SetActive(false);
        }
        creditos.SetActive(false);
        inicio.SetActive(true);
        EventSystem.current.SetSelectedGameObject(jugar.gameObject);
    }

    public void Jugar()
    {
        if (cargando) return;
        if (!Application.CanStreamedLevelBeLoaded(primerEscenario))
        {
            estado.text = "No se pudo encontrar el primer escenario.";
            Debug.LogError("Agrega el escenario a Build Profiles: " + primerEscenario);
            return;
        }
        StartCoroutine(CargarEscenario());
    }

    private IEnumerator CargarEscenario()
    {
        cargando = true;
        ConfiguracionJuego.Guardar();
        textoJugar.text = "CARGANDO...";
        foreach (var boton in inicio.GetComponentsInChildren<Button>()) boton.interactable = false;
        if (audioSourceMusica != null) audioSourceMusica.volume = volumenMusica * ConfiguracionJuego.FactorMusica * 0.4f;
        // Permite dibujar el indicador antes de iniciar la carga.
        yield return null;
        yield return SceneManager.LoadSceneAsync(primerEscenario, LoadSceneMode.Single);
    }

    private void ConfigurarAudioYTormenta()
    {
        var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
        bool hayActivo = false;
        foreach (var l in listeners)
        {
            if (l != null && l.enabled) hayActivo = true;
        }
        if (!hayActivo && Camera.main != null && Camera.main.GetComponent<AudioListener>() == null)
        {
            Camera.main.gameObject.AddComponent<AudioListener>();
        }

#if UNITY_EDITOR
        if (musicaFondo == null)
            musicaFondo = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambiente/ambientehorror.mp3");
        if (clipsTruenos == null || clipsTruenos.Length == 0 || System.Array.TrueForAll(clipsTruenos, c => c == null))
        {
            var t1 = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambiente/trueno.mp3");
            var t2 = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambiente/trueno2.mp3");
            clipsTruenos = new[] { t1, t2 };
        }
#endif

        audioSourceMusica = gameObject.AddComponent<AudioSource>();
        audioSourceMusica.playOnAwake = false;
        audioSourceMusica.loop = true;
        audioSourceMusica.spatialBlend = 0f;
        ActualizarVolumenesMenu();
        if (musicaFondo != null)
        {
            audioSourceMusica.clip = musicaFondo;
            audioSourceMusica.Play();
        }

        audioSourceTrueno = gameObject.AddComponent<AudioSource>();
        audioSourceTrueno.playOnAwake = false;
        audioSourceTrueno.loop = false;
        audioSourceTrueno.spatialBlend = 0f;
        audioSourceTrueno.volume = 1f;
    }

    private IEnumerator RutinaRelampagosMenu()
    {
        yield return new WaitForSecondsRealtime(Random.Range(2.0f, 3.8f));

        while (!cargando)
        {
            yield return StartCoroutine(DispararDestelloYTrueno());
            float espera = Random.Range(intervaloMinRelampago, Mathf.Max(intervaloMinRelampago + 0.5f, intervaloMaxRelampago));
            yield return new WaitForSecondsRealtime(espera);
        }
    }

    private IEnumerator DispararDestelloYTrueno()
    {
        if (audioSourceTrueno != null && clipsTruenos != null && clipsTruenos.Length > 0)
        {
            var validos = new System.Collections.Generic.List<AudioClip>();
            foreach (var c in clipsTruenos)
            {
                if (c != null) validos.Add(c);
            }
            if (validos.Count > 0)
            {
                audioSourceTrueno.PlayOneShot(validos[Random.Range(0, validos.Count)], volumenTrueno * ConfiguracionJuego.FactorEfectos);
            }
        }

        // Primer destello intenso
        FijarAlphaDestello(0.55f);
        yield return new WaitForSecondsRealtime(0.06f);
        FijarAlphaDestello(0.10f);
        yield return new WaitForSecondsRealtime(0.05f);

        // Segundo destello breve
        FijarAlphaDestello(0.42f);
        yield return new WaitForSecondsRealtime(0.07f);

        // Desvanecimiento suave
        float t = 0f;
        const float dur = 0.42f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            FijarAlphaDestello(Mathf.Lerp(0.42f, 0f, Mathf.Clamp01(t / dur)));
            yield return null;
        }
        FijarAlphaDestello(0f);
    }

    private void FijarAlphaDestello(float alpha)
    {
        if (destelloRelampago == null) return;
        Color c = destelloRelampago.color;
        c.a = Mathf.Clamp01(alpha);
        destelloRelampago.color = c;
    }

    public void Salir()
    {
        if (cargando) return;
        ConfiguracionJuego.Guardar();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ActualizarVolumenesMenu()
    {
        if (audioSourceMusica != null && !cargando)
            audioSourceMusica.volume = volumenMusica * ConfiguracionJuego.FactorMusica;
    }

    private void CrearPanelOpciones(RectTransform pantalla)
    {
        var rectOpciones = Elemento("Opciones", pantalla);
        rectOpciones.anchorMin = rectOpciones.anchorMax = new Vector2(0.075f, 0.5f);
        rectOpciones.pivot = new Vector2(0f, 0.5f);
        rectOpciones.sizeDelta = new Vector2(1450f, 860f);
        opcionesPanel = rectOpciones.gameObject;

        Etiqueta("Sección", rectOpciones, "02  /  AJUSTES", 17, new Vector2(0f, -10f), new Vector2(650f, 30f), acento);
        Etiqueta("Título opciones", rectOpciones, "OPCIONES", 78, new Vector2(-3f, -44f), new Vector2(670f, 100f), marfil, true);
        var lineaOpciones = Placa("Línea opciones", rectOpciones, acento);
        Posicionar(lineaOpciones.rectTransform, new Vector2(0f, -138f), new Vector2(64f, 2f));

        // Columna izquierda: ajustes reales guardados en ConfiguracionJuego.
        var fondoAjustes = Placa("Panel Ajustes", rectOpciones, new Color(0.06f, 0.06f, 0.06f, 0.62f));
        Posicionar(fondoAjustes.rectTransform, new Vector2(0f, -154f), new Vector2(820f, 566f));

        const float yInicial = -168f;
        const float pasoY = 54f;

        var sldGeneral = CrearFilaSlider(rectOpciones, "Volumen General", yInicial + pasoY * 0f, 0f, 1f,
            () => ConfiguracionJuego.VolumenGeneral,
            v => ConfiguracionJuego.VolumenGeneral = v,
            v => Mathf.RoundToInt(v * 100f) + "%");

        var sldMusica = CrearFilaSlider(rectOpciones, "Volumen Música", yInicial - pasoY * 1f, 0f, 1f,
            () => ConfiguracionJuego.FactorMusica,
            v => { ConfiguracionJuego.FactorMusica = v; ActualizarVolumenesMenu(); },
            v => Mathf.RoundToInt(v * 100f) + "%");

        var sldEfectos = CrearFilaSlider(rectOpciones, "Volumen Efectos", yInicial - pasoY * 2f, 0f, 1f,
            () => ConfiguracionJuego.FactorEfectos,
            v => ConfiguracionJuego.FactorEfectos = v,
            v => Mathf.RoundToInt(v * 100f) + "%");

        var sldSensibilidad = CrearFilaSlider(rectOpciones, "Sensibilidad Ratón", yInicial - pasoY * 3f, 0.15f, 1.50f,
            () => ConfiguracionJuego.SensibilidadRaton,
            v => ConfiguracionJuego.SensibilidadRaton = v,
            v => v.ToString("0.00"));

        var btnBalanceo = CrearFilaSelector(rectOpciones, "Balanceo Cámara", yInicial - pasoY * 4f,
            () => ConfiguracionJuego.BalanceoCamara = !ConfiguracionJuego.BalanceoCamara,
            () => ConfiguracionJuego.BalanceoCamara ? "ACTIVADO" : "DESACTIVADO");

        var btnFormato = CrearFilaSelector(rectOpciones, "Formato Cámara", yInicial - pasoY * 5f,
            () => ConfiguracionJuego.FormatoCamara4x3 = !ConfiguracionJuego.FormatoCamara4x3,
            () => ConfiguracionJuego.FormatoCamara4x3 ? "4:3 CLÁSICO" : "16:9 PANORÁMICA");

        var btnVhs = CrearFilaSelector(rectOpciones, "Efectos VHS", yInicial - pasoY * 6f,
            () => ConfiguracionJuego.EfectosVHS = !ConfiguracionJuego.EfectosVHS,
            () => ConfiguracionJuego.EfectosVHS ? "COMPLETOS" : "SUAVES");

        var btnPantalla = CrearFilaSelector(rectOpciones, "Pantalla", yInicial - pasoY * 7f,
            () => ConfiguracionJuego.PantallaCompleta = !ConfiguracionJuego.PantallaCompleta,
            () => ConfiguracionJuego.PantallaCompleta ? "COMPLETA" : "VENTANA");

        var btnVSync = CrearFilaSelector(rectOpciones, "V-Sync", yInicial - pasoY * 8f,
            () => ConfiguracionJuego.VSyncActivo = !ConfiguracionJuego.VSyncActivo,
            () => ConfiguracionJuego.VSyncActivo ? "ACTIVADO" : "DESACTIVADO");

        var btnCalidad = CrearFilaSelector(rectOpciones, "Calidad Gráfica", yInicial - pasoY * 9f,
            () =>
            {
                int total = Mathf.Max(1, QualitySettings.names.Length);
                ConfiguracionJuego.IndiceCalidad = (ConfiguracionJuego.IndiceCalidad + 1) % total;
            },
            () =>
            {
                string[] nombres = QualitySettings.names;
                if (nombres == null || nombres.Length == 0) return "ESTÁNDAR";
                int idx = Mathf.Clamp(ConfiguracionJuego.IndiceCalidad, 0, nombres.Length - 1);
                return nombres[idx].ToUpperInvariant();
            });

        refrescarOpcionesUI = () =>
        {
            sldGeneral?.Invoke();
            sldMusica?.Invoke();
            sldEfectos?.Invoke();
            sldSensibilidad?.Invoke();
            btnBalanceo?.Invoke();
            btnFormato?.Invoke();
            btnVhs?.Invoke();
            btnPantalla?.Invoke();
            btnVSync?.Invoke();
            btnCalidad?.Invoke();
        };

        // Columna derecha: referencia de controles actuales del proyecto.
        var fondoControles = Placa("Panel Controles", rectOpciones, new Color(0.06f, 0.06f, 0.06f, 0.72f));
        Posicionar(fondoControles.rectTransform, new Vector2(890f, -154f), new Vector2(560f, 566f));
        var barraTopControles = Placa("Barra Controles", fondoControles.transform, acento);
        Posicionar(barraTopControles.rectTransform, Vector2.zero, new Vector2(560f, 2f));

        Etiqueta("Título controles", fondoControles.transform, "CONTROLES", 20, new Vector2(28f, -24f), new Vector2(500f, 32f), acento);
        (string tecla, string accion)[] controles =
        {
            ("W A S D", "Moverse"),
            ("SHIFT", "Correr"),
            ("RATÓN", "Mirar"),
            ("E", "Interactuar / Recoger"),
            ("C", "Cámara VHS (Activar / Ocultar)"),
            ("F", "Linterna (Nivel 2)"),
            ("1 - 9", "Inventario (Nivel 2)"),
            ("ESC", "Regresar al menú anterior")
        };

        for (int i = 0; i < controles.Length; i++)
        {
            float cy = -74f - i * 50f;
            var fila = Placa("Fila control " + i, fondoControles.transform, new Color(0.12f, 0.11f, 0.10f, 0.35f));
            Posicionar(fila.rectTransform, new Vector2(28f, cy), new Vector2(504f, 40f));
            var txtTecla = Etiqueta("Tecla", fila.transform, controles[i].tecla, 19, new Vector2(14f, -6f), new Vector2(140f, 28f), acento);
            txtTecla.alignment = TextAnchor.MiddleLeft;
            var txtAccion = Etiqueta("Acción", fila.transform, controles[i].accion, 20, new Vector2(160f, -6f), new Vector2(330f, 28f), marfil);
            txtAccion.alignment = TextAnchor.MiddleLeft;
        }

        Etiqueta("Nota ajustes", fondoControles.transform, "Los cambios de audio, vídeo y cámara se guardan automáticamente y se aplican al cargar cada nivel.", 16, new Vector2(28f, -492f), new Vector2(504f, 56f), new Color(0.62f, 0.61f, 0.56f));

        // Botones inferiores.
        regresarOpciones = CrearBotonEnPosicion(rectOpciones, "RegresarOpciones", "REGRESAR AL INICIO", new Vector2(0f, -744f), new Vector2(395f, 64f), MostrarInicio);
        CrearBotonEnPosicion(rectOpciones, "Restablecer", "RESTABLECER", new Vector2(425f, -744f), new Vector2(395f, 64f), () =>
        {
            ConfiguracionJuego.RestablecerPorDefecto();
            ConfiguracionJuego.Guardar();
            ActualizarVolumenesMenu();
            refrescarOpcionesUI?.Invoke();
        });

        opcionesPanel.SetActive(false);
    }

    private System.Action CrearFilaSlider(
        Transform parent,
        string etiquetaTexto,
        float y,
        float min,
        float max,
        System.Func<float> getter,
        System.Action<float> setter,
        System.Func<float, string> formateador)
    {
        var fila = Placa("Fila " + etiquetaTexto, parent, new Color(0.12f, 0.11f, 0.10f, 0.28f));
        Posicionar(fila.rectTransform, new Vector2(20f, y), new Vector2(780f, 46f));

        var lblNombre = Etiqueta("Nombre", fila.transform, etiquetaTexto, 21, new Vector2(16f, -8f), new Vector2(290f, 30f), marfil);
        lblNombre.alignment = TextAnchor.MiddleLeft;

        var lblValor = Etiqueta("Valor", fila.transform, string.Empty, 20, new Vector2(675f, -8f), new Vector2(90f, 30f), marfil);
        lblValor.alignment = TextAnchor.MiddleRight;

        // Slider limpio compatible con Render/UI de Unity sin sprites por defecto.
        var sliderObj = Elemento("Slider", fila.transform);
        Posicionar(sliderObj, new Vector2(320f, -15f), new Vector2(338f, 16f));
        var bg = sliderObj.gameObject.AddComponent<Image>();
        bg.color = new Color(0.18f, 0.17f, 0.16f, 0.95f);

        var fillArea = Elemento("Fill Area", sliderObj);
        Estirar(fillArea);
        var fillRect = Elemento("Fill", fillArea);
        Estirar(fillRect);
        var fillImg = fillRect.gameObject.AddComponent<Image>();
        fillImg.color = acento;
        fillImg.raycastTarget = false;

        var handleArea = Elemento("Handle Slide Area", sliderObj);
        Estirar(handleArea);
        handleArea.offsetMin = new Vector2(7f, 0f);
        handleArea.offsetMax = new Vector2(-7f, 0f);
        var handleRect = Elemento("Handle", handleArea);
        handleRect.sizeDelta = new Vector2(14f, 12f);
        var handleImg = handleRect.gameObject.AddComponent<Image>();
        handleImg.color = marfil;

        var slider = sliderObj.gameObject.AddComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;

        var colores = slider.colors;
        colores.normalColor = marfil;
        colores.highlightedColor = Color.white;
        colores.selectedColor = Color.white;
        colores.pressedColor = acento;
        slider.colors = colores;

        slider.onValueChanged.AddListener(val =>
        {
            setter(val);
            lblValor.text = formateador(val);
        });

        System.Action sincronizar = () =>
        {
            float v = Mathf.Clamp(getter(), min, max);
            slider.SetValueWithoutNotify(v);
            lblValor.text = formateador(v);
        };
        sincronizar();
        return sincronizar;
    }

    private System.Action CrearFilaSelector(
        Transform parent,
        string etiquetaTexto,
        float y,
        System.Action alPulsar,
        System.Func<string> textoActual)
    {
        var fila = Placa("Fila " + etiquetaTexto, parent, new Color(0.12f, 0.11f, 0.10f, 0.28f));
        Posicionar(fila.rectTransform, new Vector2(20f, y), new Vector2(780f, 46f));

        var lblNombre = Etiqueta("Nombre", fila.transform, etiquetaTexto, 21, new Vector2(16f, -8f), new Vector2(360f, 30f), marfil);
        lblNombre.alignment = TextAnchor.MiddleLeft;

        var btnPlaca = Placa("Botón Valor", fila.transform, new Color(0.17f, 0.15f, 0.14f, 0.85f));
        btnPlaca.raycastTarget = true;
        Posicionar(btnPlaca.rectTransform, new Vector2(440f, -5f), new Vector2(326f, 36f));

        var btn = btnPlaca.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnPlaca;
        var colores = btn.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(2.4f, 1.45f, 1.25f, 1f);
        colores.selectedColor = colores.highlightedColor;
        colores.pressedColor = new Color(3.2f, 1.55f, 1.25f, 1f);
        colores.fadeDuration = 0.1f;
        btn.colors = colores;

        var lblEstado = Etiqueta("Valor", btnPlaca.transform, string.Empty, 19, new Vector2(10f, -4f), new Vector2(306f, 28f), marfil);
        lblEstado.alignment = TextAnchor.MiddleCenter;

        System.Action sincronizar = () => lblEstado.text = textoActual();
        btn.onClick.AddListener(() =>
        {
            alPulsar();
            ConfiguracionJuego.Guardar();
            sincronizar();
        });

        sincronizar();
        return sincronizar;
    }

    private Button CrearBotonEnPosicion(Transform parent, string nombre, string texto, Vector2 pos, Vector2 tam, UnityEngine.Events.UnityAction accion)
    {
        var placa = Placa(nombre, parent, new Color(0.12f, 0.11f, 0.10f, 0.35f));
        placa.raycastTarget = true;
        Posicionar(placa.rectTransform, pos, tam);
        var boton = placa.gameObject.AddComponent<Button>();
        boton.targetGraphic = placa;
        var colores = boton.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(2.8f, 1.6f, 1.3f, 1f);
        colores.selectedColor = colores.highlightedColor;
        colores.pressedColor = new Color(4f, 1.7f, 1.3f, 1f);
        colores.fadeDuration = 0.12f;
        boton.colors = colores;
        var etiqueta = Etiqueta("Texto", placa.transform, texto, 24, new Vector2(18f, -10f), new Vector2(tam.x - 36f, tam.y - 20f), marfil);
        etiqueta.alignment = TextAnchor.MiddleCenter;
        if (accion != null) boton.onClick.AddListener(accion);
        return boton;
    }

    private Button CrearBoton(Transform parent, string nombre, string texto, float y, UnityEngine.Events.UnityAction accion)
    {
        var placa = Placa(nombre, parent, new Color(0.12f, 0.11f, 0.10f, 0.18f));
        placa.raycastTarget = true;
        Posicionar(placa.rectTransform, new Vector2(0f, y), new Vector2(570f, 68f));
        var boton = placa.gameObject.AddComponent<Button>();
        boton.targetGraphic = placa;
        var colores = boton.colors;
        colores.normalColor = Color.white;
        colores.highlightedColor = new Color(2.8f, 1.6f, 1.3f, 1f);
        colores.selectedColor = colores.highlightedColor;
        colores.pressedColor = new Color(4f, 1.7f, 1.3f, 1f);
        colores.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.25f);
        colores.fadeDuration = 0.12f;
        boton.colors = colores;
        var etiqueta = Etiqueta("Texto", placa.transform, texto, 31, new Vector2(22f, -12f), new Vector2(530f, 44f), accion == null ? new Color(0.40f, 0.41f, 0.38f) : marfil);
        etiqueta.alignment = TextAnchor.MiddleLeft;
        if (accion != null) boton.onClick.AddListener(accion);
        return boton;
    }

    private Text Etiqueta(string nombre, Transform parent, string texto, int size, Vector2 position, Vector2 dimensions, Color color, bool terror = false)
    {
        var rect = Elemento(nombre, parent);
        Posicionar(rect, position, dimensions);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = terror && fuenteTerror != null ? fuenteTerror : fuente;
        label.text = texto;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.UpperLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = terror ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
        label.lineSpacing = terror ? 0.9f : 1f;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Elemento(string nombre, Transform parent)
    {
        var rect = new GameObject(nombre, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image Placa(string nombre, Transform parent, Color color)
    {
        var image = Elemento(nombre, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Posicionar(RectTransform rect, Vector2 position, Vector2 dimensions)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
    }

    private static void Estirar(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Texture2D CrearGrano()
    {
        var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Point;
        var pixels = new Color32[128 * 128];
        var random = new System.Random(17);
        for (int i = 0; i < pixels.Length; i++)
        {
            byte value = (byte)random.Next(30, 225);
            pixels[i] = new Color32(value, value, value, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D CrearVineta()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2((x / (size - 1f) - 0.5f) * 1.6f, (y / (size - 1f) - 0.5f) * 1.6f).magnitude;
                pixels[y * size + x] = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 0.62f, radius));
            }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void OnDestroy()
    {
        ConfiguracionJuego.Guardar();
        if (texturaGrano != null) Destroy(texturaGrano);
        if (texturaVineta != null) Destroy(texturaVineta);
    }
}
