using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ControladorAcciones : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private ControladorEquipamiento equipamiento;
    [SerializeField] private Canvas canvas;
    [SerializeField] private DefinicionObjeto tarjetaBoss;
    [SerializeField] private Texture2D imagenBoss;
    [SerializeField] private DefinicionObjeto tarjetaMcLovin;
    [SerializeField] private Texture2D imagenMcLovin;

    private GameObject panelInspeccion;
    private RawImage imagenTarjeta;
    private EntradaInventario tarjetaInspeccionada;
    private float tiempoInspeccion;

    private void Awake()
    {
        if (equipamiento == null)
            equipamiento = GetComponent<ControladorEquipamiento>();

        if (equipamiento == null)
            Debug.LogError("No se encontró ControladorEquipamiento.", this);
    }

    private void Update()
    {
        if (Keyboard.current == null || equipamiento == null)
            return;

        if (tarjetaInspeccionada != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CerrarInspeccion();
            return;
        }

        if (Keyboard.current.fKey.wasPressedThisFrame)
            EjecutarAccion();
    }

    private void LateUpdate()
    {
        if (tarjetaInspeccionada == null)
            return;

        if (equipamiento.ObjetoEquipado != tarjetaInspeccionada)
        {
            CerrarInspeccion();
            return;
        }

        tiempoInspeccion += Time.unscaledDeltaTime;
        float escala = Mathf.SmoothStep(0.85f, 1f, tiempoInspeccion / 0.18f);
        imagenTarjeta.rectTransform.localScale = Vector3.one * escala;
    }

    private void EjecutarAccion()
    {
        if (tarjetaInspeccionada != null)
        {
            CerrarInspeccion();
            return;
        }

        EntradaInventario entrada = equipamiento.ObjetoEquipado;
        DefinicionObjeto definicion = entrada?.definicion;
        if (definicion != null && (definicion == tarjetaBoss || definicion == tarjetaMcLovin))
        {
            MostrarTarjeta(entrada, definicion == tarjetaBoss ? imagenBoss : imagenMcLovin);
            return;
        }

        if (UsarConsumible(entrada))
            return;

        GameObject objetoVisual = equipamiento.ObjetoVisual;
        if (objetoVisual != null)
            objetoVisual.GetComponentInChildren<AccionHerramienta>(true)?.Ejecutar();
    }

    private bool UsarConsumible(EntradaInventario entrada)
    {
        switch (entrada?.definicion?.IdObjeto)
        {
            case "Adrenalina":
                if (equipamiento.TryGetComponent(out PlayerMovement movimiento) &&
                    (movimiento.Velocidad < 8f || movimiento.VelocidadEsprint < 12f) &&
                    equipamiento.ConsumirEquipado())
                {
                    movimiento.Velocidad = Mathf.Max(movimiento.Velocidad, 8f);
                    movimiento.VelocidadEsprint = Mathf.Max(movimiento.VelocidadEsprint, 12f);
                }
                return true;
            case "BotellaPildoras":
                CurarConConsumible(50f);
                return true;
            case "Pan":
                CurarConConsumible(25f);
                return true;
            default:
                return false;
        }
    }

    private void CurarConConsumible(float cantidad)
    {
        if (equipamiento.TryGetComponent(out VidaJugador vida) &&
            vida.VidaActual > 0f && vida.VidaActual < vida.VidaMaxima && equipamiento.ConsumirEquipado())
            vida.Curar(cantidad);
    }

    private void MostrarTarjeta(EntradaInventario entrada, Texture2D textura)
    {
        if (canvas == null || textura == null)
        {
            Debug.LogWarning("Falta el Canvas o la imagen de la tarjeta para inspeccionarla.", this);
            return;
        }

        if (panelInspeccion == null)
            ConstruirPanel();

        tarjetaInspeccionada = entrada;
        imagenTarjeta.texture = textura;
        float escala = Mathf.Min(800f / textura.width, 610f / textura.height);
        imagenTarjeta.rectTransform.sizeDelta = new Vector2(textura.width, textura.height) * escala;
        imagenTarjeta.rectTransform.localScale = Vector3.one * 0.85f;
        tiempoInspeccion = 0;
        panelInspeccion.transform.SetAsLastSibling();
        panelInspeccion.SetActive(true);
    }

    private void ConstruirPanel()
    {
        panelInspeccion = new GameObject("Inspección de tarjeta", typeof(RectTransform), typeof(Image));
        var panel = (RectTransform)panelInspeccion.transform;
        panel.SetParent(canvas.transform, false);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        Image fondo = panelInspeccion.GetComponent<Image>();
        fondo.color = new Color(0.015f, 0.03f, 0.02f, 0.82f);
        fondo.raycastTarget = false;

        var foto = new GameObject("Tarjeta", typeof(RectTransform), typeof(RawImage));
        foto.transform.SetParent(panel, false);
        imagenTarjeta = foto.GetComponent<RawImage>();
        imagenTarjeta.raycastTarget = false;
        imagenTarjeta.rectTransform.anchorMin = imagenTarjeta.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        imagenTarjeta.rectTransform.anchoredPosition = Vector2.zero;

        var pista = new GameObject("Cerrar inspección", typeof(RectTransform), typeof(Text));
        pista.transform.SetParent(panel, false);
        Text texto = pista.GetComponent<Text>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.fontSize = 22;
        texto.alignment = TextAnchor.MiddleCenter;
        texto.color = new Color(0.71f, 0.97f, 0.77f);
        texto.text = "F / ESC  ·  Bajar tarjeta";
        texto.raycastTarget = false;
        texto.rectTransform.anchoredPosition = new Vector2(0f, -350f);
        texto.rectTransform.sizeDelta = new Vector2(420f, 40f);
    }

    private void CerrarInspeccion()
    {
        tarjetaInspeccionada = null;
        if (panelInspeccion != null)
            panelInspeccion.SetActive(false);
    }

    private void OnDisable() => CerrarInspeccion();

    private void OnDestroy()
    {
        if (panelInspeccion != null)
            Destroy(panelInspeccion);
    }
}
