using UnityEngine;

// Fija la emisión de unos renderers al empezar (por ejemplo, pantallas y pilotos del búnker
// apagados durante el apagón). Usa MaterialPropertyBlock, así no toca los materiales del modelo.
public class AjusteEmision : MonoBehaviour
{
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    public Renderer[] objetivos;
    [ColorUsage(false, true)] public Color emision = Color.black;

    void Start()
    {
        var bloque = new MaterialPropertyBlock();
        foreach (var r in objetivos)
        {
            if (r == null) continue;
            r.GetPropertyBlock(bloque);
            bloque.SetColor(EmissionColor, emision);
            r.SetPropertyBlock(bloque);
        }
    }
}
