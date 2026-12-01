
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ControlLuces : MonoBehaviour
{
    [Header("Materiales de luces normales")]
    public Material lucesnormales;

    [SerializeField] private ControlLucesIntermitentes intermitentes;

    [Header("Iluminación general")]
    public Volume volumenGlobal;

    [Range(-10f, 0f)]
    public float exposicionApagada = -3f;

    [Range(0f, 1f)]
    public float ambienteApagado = 0.5f;

    private static readonly int Emision = Shader.PropertyToID("_EmissionColor");
    private Color ambienteOriginal;
    private ColorAdjustments ajustesColor;
    private float exposicionOriginal;

    private bool inicializado;

    private void Inicializar()
    {
        if (inicializado)
            return;
        inicializado = true;

        // Guardar valores originales
        ambienteOriginal = RenderSettings.ambientLight;

        if (volumenGlobal != null &&
            volumenGlobal.profile.TryGet(
                out ajustesColor))
        {
            exposicionOriginal =
                ajustesColor.postExposure.value;

            ajustesColor.postExposure.overrideState = true;
        }
        else
        {
            Debug.LogError(
                "Falta Global Volume o Color Adjustments."
            );
        }
    }

    public void ApagarLuces()
    {
        Inicializar();
        AjustarEmision(Color.black);
        if (intermitentes != null)
            intermitentes.IniciarParpadeo();

        RenderSettings.ambientLight =
            ambienteOriginal * ambienteApagado;

        if (ajustesColor != null)
        {
            ajustesColor.postExposure.value =
                exposicionApagada;
        }

        Debug.Log("APAGÓN: Luces normales apagadas.");
    }

    public void EncenderLuces()
    {
        Inicializar();
        AjustarEmision(Color.white);
        if (intermitentes != null)
            intermitentes.DetenerParpadeo();

        RenderSettings.ambientLight =
            ambienteOriginal;

        if (ajustesColor != null)
        {
            ajustesColor.postExposure.value =
                exposicionOriginal;
        }

        Debug.Log("ILUMINACIÓN RESTAURADA.");
    }

    public bool EsLuzIntermitente(Light luz) =>
        intermitentes != null && intermitentes.ContieneLuz(luz);

    private void AjustarEmision(Color color)
    {
        if (lucesnormales == null || !lucesnormales.HasProperty(Emision))
            return;

        lucesnormales.EnableKeyword("_EMISSION");
        lucesnormales.SetColor(Emision, color);
    }
}
