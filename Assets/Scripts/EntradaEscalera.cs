using UnityEngine;

// Boca de una escalera vista desde arriba (por ejemplo el borde de un pozo). Al mirarla,
// InteraccionJugador ofrece "E · Bajar por la escalera" y el jugador se engancha a ella
// deslizándose suavemente sobre el hueco.
public class EntradaEscalera : MonoBehaviour
{
    public EscaleraTrepable escalera;
    [Tooltip("Punto sobre el hueco donde quedan los pies del jugador al engancharse.")]
    public Transform puntoEnganche;
    [Tooltip("Desactivada mientras la boca está tapada (escotilla cerrada).")]
    public bool habilitada = true;
    public string texto = "E · Bajar por la escalera";

    public bool Disponible => habilitada && isActiveAndEnabled && escalera != null && puntoEnganche != null;

    // Solo desde arriba: no estando ya en la escalera ni mirando el pozo desde el fondo.
    public bool PuedeBajar(PlayerMovement jugador)
    {
        if (!Disponible || jugador == null || jugador.EnEscalera) return false;
        return jugador.transform.position.y > puntoEnganche.position.y - 1.5f;
    }

    public void Bajar(PlayerMovement jugador)
    {
        if (!PuedeBajar(jugador)) return;
        jugador.EngancharEscalera(escalera, puntoEnganche.position);
    }
}
