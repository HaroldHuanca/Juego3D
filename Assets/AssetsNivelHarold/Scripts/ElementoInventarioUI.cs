
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ElementoInventarioUI : MonoBehaviour
{
    [Header("Elementos")]
    [SerializeField] private Image imagenIcono;
    [SerializeField] private TMP_Text textoNombre;
    [SerializeField] private TMP_Text textoCantidad;

    public void Configurar(EntradaInventario objeto, int indice)
    {
        if (imagenIcono != null)
        {
            imagenIcono.sprite = objeto.icono;
            imagenIcono.enabled = objeto.icono != null;
        }

        if (textoNombre != null)
            textoNombre.text = indice < 9
                ? $"<color=#59FF8C>{indice + 1}</color>  {objeto.nombre}"
                : objeto.nombre;

        if (textoCantidad != null)
        {
            textoCantidad.text = objeto.acumulable
                ? "x" + objeto.cantidad
                : "";
        }
    }
}
