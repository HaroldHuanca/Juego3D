using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CorreoLaptopHarold : MonoBehaviour
{
    [SerializeField] private GameObject objetoAlLeer;
    [SerializeField] private DefinicionObjeto definicionAlLeer;
    [SerializeField] private Transform referenciaFrontal;
    [SerializeField] private string asunto = "ID del Jefe";
    [SerializeField, TextArea(3, 7)] private string mensaje =
        "EL JEFE SIGUE OLVIDANDO SU ID SOBRE LOS ESCRITORIOS DE LAS INSTALACIONES, SI ALGUIEN LO ENCUENTRA QUE SE ENTREGUE EN RECURSOS HUMANOS O SE ENTREGE A SU DUEÑO LO ANTES POSIBLE";
    [SerializeField] private Material blanco;
    [SerializeField] private AudioClip sonidoClick;
    private AudioSource audioCorreo;
    private MeshRenderer carcasa;
    private MeshRenderer pantalla;
    private Mesh mallaPantalla;
    private GameObject ventanaCorreo;
    private Font fuente;
    private bool esInforme;
    private bool pistaMostrada;

    public string IndicadorLectura => esInforme ? "E  ·  Leer informe" : "E  ·  Leer correo";

    public Transform ObjetoRevelado => objetoAlLeer != null ? objetoAlLeer.transform : null;

    public void MostrarObjetoRevelado(bool visible)
    {
        if (objetoAlLeer != null && objetoAlLeer.activeSelf != visible)
            objetoAlLeer.SetActive(visible);
    }

    public bool Leido { get; private set; }

    public bool CorreoAbierto => ventanaCorreo != null && ventanaCorreo.activeSelf;

    public bool PuedeResaltar => isActiveAndEnabled && !CorreoAbierto;

    public static System.Collections.Generic.List<CorreoLaptopHarold> BuscarEnEscena(Scene escena)
    {
        if (string.Equals(escena.name, "NIvelHarold", System.StringComparison.OrdinalIgnoreCase))
            ConfigurarInformesDeSalida(escena);
        var correos = new System.Collections.Generic.List<CorreoLaptopHarold>();
        foreach (CorreoLaptopHarold correo in FindObjectsByType<CorreoLaptopHarold>(FindObjectsInactive.Include))
        {
            if (correo.gameObject.scene == escena)
                correos.Add(correo);
        }
        return correos;
    }

    private static void ConfigurarInformesDeSalida(Scene escena)
    {
        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            foreach (Transform objeto in raiz.GetComponentsInChildren<Transform>())
            {
                if (!objeto.gameObject.activeInHierarchy || !EsNombreDeCarpeta(objeto.name) ||
                    objeto.GetComponentInChildren<MeshRenderer>() == null)
                    continue;

                if (!objeto.TryGetComponent(out CorreoLaptopHarold informe))
                    informe = objeto.gameObject.AddComponent<CorreoLaptopHarold>();

                informe.esInforme = true;
                informe.asunto = "Protocolo de apertura de salidas";
                informe.mensaje = "<b>Operación normal</b>\nLas salidas se abren desde el exterior mediante códigos de seguridad.\n\n" +
                    "<b>Emergencia</b>\nSi fallan las tres fuentes de energía de la instalación, " +
                    "se puede usar la llave maestra para abrir las salidas.";
            }
        }
    }

    private static bool EsNombreDeCarpeta(string nombre)
    {
        nombre = nombre.Trim();
        int sufijo = nombre.LastIndexOf(" (", System.StringComparison.Ordinal);
        if (sufijo >= 0 && nombre.EndsWith(")", System.StringComparison.Ordinal) &&
            int.TryParse(nombre.Substring(sufijo + 2, nombre.Length - sufijo - 3), out _))
            nombre = nombre.Substring(0, sufijo);

        return string.Equals(nombre, "Folder", System.StringComparison.OrdinalIgnoreCase);
    }

    private void Awake()
    {
        carcasa = GetComponentInChildren<MeshRenderer>();
    }

    public bool EstaCerca(Vector3 posicion, float alcance)
    {
        if (!isActiveAndEnabled || alcance <= 0f)
            return false;

        return DistanciaCuadrada(posicion) <= alcance * alcance;
    }

    public float DistanciaCuadrada(Vector3 posicion) => carcasa != null
        ? carcasa.bounds.SqrDistance(posicion)
        : (transform.position - posicion).sqrMagnitude;

    public void Leer()
    {
        if (!isActiveAndEnabled || CorreoAbierto)
            return;

        if (ventanaCorreo == null)
            CrearVentanaCorreo();

        ventanaCorreo.SetActive(true);
        Leido = true;
        if (!esInforme && sonidoClick != null)
        {
            if (audioCorreo == null)
            {
                audioCorreo = gameObject.AddComponent<AudioSource>();
                audioCorreo.playOnAwake = false;
                audioCorreo.spatialBlend = 0f;
            }

            audioCorreo.PlayOneShot(sonidoClick);
        }
        if (definicionAlLeer == null || definicionAlLeer.IdObjeto != "Llaves")
            MostrarObjetoRevelado(true);

    }

    public void CerrarCorreo()
    {
        if (!CorreoAbierto)
            return;

        ventanaCorreo.SetActive(false);
    }

    public void RecordarPista(GuionNivelHarold guion)
    {
        if (pistaMostrada || guion == null)
            return;

        pistaMostrada = true;
        var momento = esInforme ? GuionNivelHarold.Momento.ProtocoloDeSalida :
            referenciaFrontal != null ? GuionNivelHarold.Momento.CorreoDeLaLlave :
            GuionNivelHarold.Momento.CorreoDelJefe;
        guion.ReproducirDialogo(momento);
    }

    private void CrearVentanaCorreo()
    {
        fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        ventanaCorreo = new GameObject("HUD Correo de la laptop", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(ventanaCorreo, gameObject.scene);
        Canvas canvas = ventanaCorreo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;
        CanvasScaler escala = ventanaCorreo.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1280, 720);
        escala.matchWidthOrHeight = 0.5f;

        CrearFondo(ventanaCorreo.transform, "Entorno", new Color(0.02f, 0.03f, 0.04f, 0.84f),
            Vector2.zero, Vector2.one);
        RectTransform panel = CrearFondo(ventanaCorreo.transform, "Correo", Color.white,
            new Vector2(0.13f, 0.17f), new Vector2(0.87f, 0.83f));
        Color tinta = new(0.09f, 0.15f, 0.21f);
        Color azul = new(0.88f, 0.92f, 0.97f);
        Color linea = new(0.87f, 0.90f, 0.93f);

        RectTransform barra = CrearFondo(panel, "Barra de aplicación", azul, Vector2.up, Vector2.one);
        barra.offsetMin = new Vector2(0f, -48f);
        CrearTexto(barra, esInforme ? "Informe interno" : "Correo interno", 20, FontStyle.Bold, tinta, 0f, 48f, 26f);

        CrearTexto(panel, asunto, 36, FontStyle.Bold, tinta, 66f, 54f, 36f);
        if (!esInforme)
        {
            CrearTexto(panel, "<b>De</b>    secretaria@empresa.pe\n<b>Para</b>  todos@empresa.pe",
                20, FontStyle.Normal, tinta, 127f, 59f, 36f);
        }
        float separadorSuperior = esInforme ? 125f : 198f;
        RectTransform separador = CrearFondo(panel, "Separador", linea, Vector2.up, Vector2.one);
        separador.offsetMin = new Vector2(36f, -separadorSuperior - 1f);
        separador.offsetMax = new Vector2(-36f, -separadorSuperior);

        Text cuerpo = CrearTexto(panel, mensaje,
            23, FontStyle.Normal, tinta, separadorSuperior + 23f, 130f, 36f);
        cuerpo.alignment = TextAnchor.UpperLeft;
        cuerpo.resizeTextForBestFit = true;
        cuerpo.resizeTextMinSize = 14;
        cuerpo.resizeTextMaxSize = 23;
        cuerpo.rectTransform.anchorMin = Vector2.zero;
        cuerpo.rectTransform.offsetMin = new Vector2(36f, 58f);
        cuerpo.rectTransform.offsetMax = new Vector2(-36f, -separadorSuperior - 23f);

        RectTransform pie = CrearFondo(panel, "Pie", azul, Vector2.zero, Vector2.right);
        pie.offsetMax = new Vector2(0f, 42f);
        Text cerrar = CrearTexto(pie, esInforme ? "E / Esc  ·  Cerrar informe" : "E / Esc  ·  Cerrar correo", 16, FontStyle.Normal, tinta, 0f, 42f, 26f);
        cerrar.alignment = TextAnchor.MiddleRight;
    }

    private static RectTransform CrearFondo(Transform padre, string nombre, Color color, Vector2 minimo, Vector2 maximo)
    {
        var objeto = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(padre, false);
        rect.anchorMin = minimo;
        rect.anchorMax = maximo;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image imagen = objeto.GetComponent<Image>();
        imagen.color = color;
        imagen.raycastTarget = false;
        return rect;
    }

    private Text CrearTexto(Transform padre, string mensaje, int tamano, FontStyle estilo,
        Color color, float margenSuperior, float alto, float margenHorizontal)
    {
        var objeto = new GameObject("Texto", typeof(RectTransform), typeof(Text));
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(padre, false);
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(margenHorizontal, -margenSuperior - alto);
        rect.offsetMax = new Vector2(-margenHorizontal, -margenSuperior);
        Text texto = objeto.GetComponent<Text>();
        texto.font = fuente;
        texto.text = mensaje;
        texto.fontSize = tamano;
        texto.fontStyle = estilo;
        texto.color = color;
        texto.alignment = TextAnchor.MiddleLeft;
        texto.raycastTarget = false;
        return texto;
    }

    private void Start()
    {
        if (esInforme)
            return;

        if (objetoAlLeer == null && definicionAlLeer != null)
        {
            foreach (ObjetoInteractuable objeto in FindObjectsByType<ObjetoInteractuable>(FindObjectsInactive.Include))
            {
                if (objeto.gameObject.scene == gameObject.scene && objeto.Definicion == definicionAlLeer)
                {
                    objetoAlLeer = objeto.gameObject;
                    break;
                }
            }

            if (objetoAlLeer == null)
                Debug.LogWarning($"El correo «{asunto}» no encontró el objeto que debe revelar.", this);
        }

        if (objetoAlLeer != null)
            objetoAlLeer.SetActive(false);

        if (carcasa == null || blanco == null ||
            !carcasa.TryGetComponent(out MeshFilter filtro) || filtro.sharedMesh == null)
        {
            Debug.LogWarning("Falta la malla o algún material visual de la pantalla de laptop (1).", this);
            return;
        }

        if (referenciaFrontal != null)
        {
            if (!carcasa.TryGetComponent(out Collider colision) || !CrearPantallaMonitor(colision))
                Debug.LogWarning("No se pudo ajustar la pantalla blanca al monitor de Compu (2).", this);
            return;
        }

        // El FBX usa un solo material para toda la carcasa. Superponer solo el área de la pantalla.
        Bounds b = filtro.sharedMesh.bounds;
        float ladoBisagra = Mathf.Sign(b.center.z);
        float fondo = b.size.z;
        float yBajo = b.min.y + b.size.y * 0.14f;
        float yAlto = b.min.y + b.size.y * 0.93f;
        float zBisagra = ladoBisagra > 0 ? b.max.z : b.min.z;
        float zBajo = zBisagra - ladoBisagra * fondo * 0.214f;
        float zAlto = zBisagra - ladoBisagra * fondo * 0.047f;
        float izquierda = b.center.x - b.extents.x * 0.91f;
        float derecha = b.center.x + b.extents.x * 0.91f;
        mallaPantalla = new Mesh { name = "Superficie de pantalla laptop (1)" };
        mallaPantalla.vertices = new[]
        {
            new Vector3(izquierda, yBajo, zBajo), new Vector3(derecha, yBajo, zBajo),
            new Vector3(izquierda, yAlto, zAlto), new Vector3(derecha, yAlto, zAlto)
        };
        mallaPantalla.triangles = ladoBisagra > 0 ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 };
        CrearRendererPantalla();
    }

    private bool CrearPantallaMonitor(Collider colision)
    {
        Bounds limites = carcasa.bounds;
        Vector3 frontal = Vector3.ProjectOnPlane(referenciaFrontal.position - limites.center, Vector3.up).normalized;
        if (frontal.sqrMagnitude < 0.1f)
            return false;

        Vector3 lateral = Vector3.Cross(Vector3.up, frontal);
        float ancho = Vector3.Dot(limites.extents,
            new Vector3(Mathf.Abs(lateral.x), 0f, Mathf.Abs(lateral.z))) * 0.66f;
        var vertices = new Vector3[4];
        for (int intento = 0; intento < 3; intento++)
        {
            bool completa = true;
            for (int esquina = 0; esquina < vertices.Length; esquina++)
            {
                float lado = esquina % 2 == 0 ? -1f : 1f;
                Vector3 origen = limites.center + frontal * 2f + lateral * (lado * ancho);
                origen.y = Mathf.Lerp(limites.min.y, limites.max.y,
                    esquina < 2 ? 0.35f + intento * 0.06f : 0.88f - intento * 0.05f);
                if (!colision.Raycast(new Ray(origen, -frontal), out RaycastHit golpe, 4f))
                {
                    completa = false;
                    break;
                }

                vertices[esquina] = carcasa.transform.InverseTransformPoint(golpe.point + golpe.normal * 0.002f);
            }
            if (completa)
            {
                mallaPantalla = new Mesh { name = "Pantalla del monitor de Compu (2)" };
                mallaPantalla.vertices = vertices;
                mallaPantalla.triangles = new[] { 0, 1, 2, 1, 3, 2 };
                CrearRendererPantalla();
                return true;
            }
            ancho *= 0.8f;
        }
        return false;
    }

    private void CrearRendererPantalla()
    {
        mallaPantalla.RecalculateNormals();
        mallaPantalla.RecalculateBounds();

        var objeto = new GameObject("Pantalla de correo", typeof(MeshRenderer), typeof(MeshFilter));
        objeto.transform.SetParent(carcasa.transform, false);
        objeto.layer = carcasa.gameObject.layer;
        objeto.GetComponent<MeshFilter>().sharedMesh = mallaPantalla;
        pantalla = objeto.GetComponent<MeshRenderer>();
        pantalla.sharedMaterial = blanco;
    }

    private void OnDisable() => CerrarCorreo();

    private void OnDestroy()
    {
        if (ventanaCorreo != null)
            Destroy(ventanaCorreo);
        if (mallaPantalla != null)
            Destroy(mallaPantalla);
    }
}
