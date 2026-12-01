using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class SalidaHarold : MonoBehaviour
{
    private const float Alcance = 2.5f;
    private const float MargenVertical = 2f;
    private const float DuracionApertura = 0.8f;

    [SerializeField] private ControladorEnergiaHarold energia;
    private Renderer hojaIzquierda;
    private Renderer hojaDerecha;
    private Bounds limitesPuerta;
    private bool abierta;

    public bool PuedeAbrirse => energia != null && energia.SegundoAcechoActivo;

    private void Awake()
    {
        MeshRenderer[] superficies = GetComponentsInChildren<MeshRenderer>();
        limitesPuerta = superficies.Length > 0 ? superficies[0].bounds : new Bounds(transform.position, Vector3.zero);
        foreach (MeshRenderer superficie in superficies)
        {
            limitesPuerta.Encapsulate(superficie.bounds);
            string malla = superficie.TryGetComponent(out MeshFilter filtro) && filtro.sharedMesh != null
                ? filtro.sharedMesh.name : string.Empty;
            if (superficie.name == "Object003" || malla == "Object003") hojaIzquierda = superficie;
            if (superficie.name == "Object006" || malla == "Object006") hojaDerecha = superficie;
        }

        AsegurarColision(hojaIzquierda);
        AsegurarColision(hojaDerecha);
    }

    public void VincularEnergia(ControladorEnergiaHarold controlador)
    {
        if (energia == null)
            energia = controlador;
    }

    private static void AsegurarColision(Renderer hoja)
    {
        if (hoja == null || hoja.GetComponent<Collider>() != null ||
            !hoja.TryGetComponent(out MeshFilter filtro) || filtro.sharedMesh == null)
            return;

        Bounds limites = filtro.sharedMesh.bounds;
        var colision = hoja.gameObject.AddComponent<BoxCollider>();
        colision.center = limites.center;
        colision.size = limites.size;
    }

    public float Distancia(Vector3 posicion, Ray vista)
    {
        if (!isActiveAndEnabled || abierta)
            return float.PositiveInfinity;

        float distancia = DistanciaHorizontal(posicion);
        Bounds zona = limitesPuerta;
        zona.Encapsulate(transform.position);
        zona.Expand(new Vector3(0.45f, MargenVertical * 2f, 0.45f));
        if (distancia <= Alcance * Alcance && posicion.y >= zona.min.y && posicion.y <= zona.max.y)
            return distancia;

        return zona.IntersectRay(vista, out float distanciaVista) && distanciaVista <= 5f
            ? distanciaVista * distanciaVista : float.PositiveInfinity;
    }

    public float DistanciaHorizontal(Vector3 posicion)
    {
        Vector3 pivote = transform.position;
        pivote.y = posicion.y;
        Vector3 posicionEnMarco = posicion;
        posicionEnMarco.y = limitesPuerta.center.y;
        return Mathf.Min(limitesPuerta.SqrDistance(posicionEnMarco), (pivote - posicion).sqrMagnitude);
    }

    public void Abrir()
    {
        abierta = true;
        foreach (Collider colision in GetComponentsInChildren<Collider>())
            colision.enabled = false;

        StartCoroutine(MostrarEscape());
    }

    private IEnumerator MostrarEscape()
    {
        var pantalla = new GameObject("Pantalla de escape", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pantalla, gameObject.scene);
        Canvas canvas = pantalla.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1200;
        CanvasScaler escala = pantalla.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920, 1080);

        CanvasGroup grupo = pantalla.GetComponent<CanvasGroup>();
        grupo.alpha = 0f;
        var fondo = new GameObject("Luz exterior", typeof(RectTransform), typeof(Image));
        fondo.transform.SetParent(pantalla.transform, false);
        AjustarAlCanvas((RectTransform)fondo.transform);
        fondo.GetComponent<Image>().color = Color.white;

        var titulo = new GameObject("ESCAPASTE", typeof(RectTransform), typeof(Text));
        titulo.transform.SetParent(fondo.transform, false);
        AjustarAlCanvas((RectTransform)titulo.transform);
        Text texto = titulo.GetComponent<Text>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.text = "ESCAPASTE";
        texto.fontSize = 82;
        texto.fontStyle = FontStyle.Bold;
        texto.alignment = TextAnchor.MiddleCenter;
        texto.color = new Color(0.12f, 0.14f, 0.16f, 0f);

        bool tieneHojas = hojaIzquierda != null && hojaDerecha != null;
        Vector3 eje = tieneHojas
            ? Vector3.ProjectOnPlane(hojaDerecha.bounds.center - hojaIzquierda.bounds.center, Vector3.up).normalized
            : Vector3.zero;
        Vector3 bisagraIzquierda = tieneHojas ? ObtenerBisagra(hojaIzquierda.bounds, -eje) : Vector3.zero;
        Vector3 bisagraDerecha = tieneHojas ? ObtenerBisagra(hojaDerecha.bounds, eje) : Vector3.zero;

        float anguloAnterior = 0f;
        for (float tiempo = 0f; tiempo < 1.4f;)
        {
            tiempo += Time.unscaledDeltaTime;
            float angulo = 90f * Mathf.SmoothStep(0f, 1f, tiempo / DuracionApertura);
            if (tieneHojas)
            {
                hojaIzquierda.transform.RotateAround(bisagraIzquierda, Vector3.up, angulo - anguloAnterior);
                hojaDerecha.transform.RotateAround(bisagraDerecha, Vector3.up, anguloAnterior - angulo);
            }
            anguloAnterior = angulo;

            grupo.alpha = Mathf.SmoothStep(0f, 1f, (tiempo - 0.2f) / 0.95f);
            Color color = texto.color;
            color.a = Mathf.SmoothStep(0f, 1f, (tiempo - 0.9f) / 0.5f);
            texto.color = color;
            yield return null;
        }
    }

    private static Vector3 ObtenerBisagra(Bounds limites, Vector3 direccion)
    {
        float mitad = Mathf.Abs(direccion.x) * limites.extents.x + Mathf.Abs(direccion.z) * limites.extents.z;
        return limites.center + direccion * mitad;
    }

    private static void AjustarAlCanvas(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
