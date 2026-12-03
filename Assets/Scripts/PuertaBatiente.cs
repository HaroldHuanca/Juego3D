using UnityEngine;

// Puerta que se abre y se cierra con E (InteraccionJugador) girando sobre su pivote,
// que debe estar en la bisagra. La rotación con la que empieza la escena es la de "cerrada".
// Es cinemática: no se puede atascar en el marco ni la empuja la física.
[RequireComponent(typeof(Rigidbody))]
public class PuertaBatiente : MonoBehaviour
{
    [Range(10f, 170f)] public float anguloApertura = 90f;
    [Tooltip("Grados por segundo.")]
    [Min(1f)] public float velocidad = 140f;
    [Tooltip("Si está activo, abre hacia el lado contrario a donde está el jugador. Si no, usa el sentido fijo.")]
    public bool abrirAlejandoseDelJugador = true;
    [Tooltip("+1 o -1: sentido del giro alrededor del eje Y del mundo cuando no se aleja del jugador.")]
    public float sentidoFijo = 1f;
    public bool empiezaAbierta = false;

    private Rigidbody rb;
    private Quaternion rotacionCerrada;
    private Vector3 centroLocal;
    private float anguloActual;
    private float anguloObjetivo;

    public bool Abierta => !Mathf.Approximately(anguloObjetivo, 0f);
    public string TextoIndicador => Abierta ? "E · Cerrar" : "E · Abrir";

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rotacionCerrada = transform.rotation;
        var col = GetComponent<Collider>();
        centroLocal = col != null ? transform.InverseTransformPoint(col.bounds.center) : Vector3.zero;
        if (empiezaAbierta)
        {
            anguloObjetivo = anguloActual = Mathf.Sign(sentidoFijo) * anguloApertura;
            transform.rotation = Quaternion.AngleAxis(anguloActual, Vector3.up) * rotacionCerrada;
        }
    }

    public void Alternar(Vector3 posicionJugador)
    {
        if (Abierta)
        {
            anguloObjetivo = 0f;
            return;
        }
        float sentido = sentidoFijo >= 0f ? 1f : -1f;
        if (abrirAlejandoseDelJugador)
        {
            // Hacia dónde se mueve el borde libre con un giro positivo (Unity es de mano izquierda).
            Vector3 radio = rotacionCerrada * Vector3.Scale(centroLocal, transform.lossyScale);
            radio.y = 0f;
            Vector3 tangente = Vector3.Cross(Vector3.up, radio);
            Vector3 haciaPuerta = transform.position + radio - posicionJugador;
            haciaPuerta.y = 0f;
            sentido = Vector3.Dot(tangente, haciaPuerta) >= 0f ? 1f : -1f;
        }
        anguloObjetivo = sentido * anguloApertura;
    }

    void FixedUpdate()
    {
        if (Mathf.Approximately(anguloActual, anguloObjetivo)) return;
        anguloActual = Mathf.MoveTowards(anguloActual, anguloObjetivo, velocidad * Time.fixedDeltaTime);
        rb.MoveRotation(Quaternion.AngleAxis(anguloActual, Vector3.up) * rotacionCerrada);
    }
}
