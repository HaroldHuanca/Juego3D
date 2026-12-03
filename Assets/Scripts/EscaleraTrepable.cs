using UnityEngine;

// Zona de escalera: mientras el centro del jugador está sobre la zona, PlayerMovement
// desactiva la gravedad y W/S lo mueven en vertical (mirando hacia abajo, W baja).
// Rozarla con el borde de la cápsula no cuenta: así se camina normal alrededor del pozo
// y solo se agarra la escalera al meterse en el hueco.
[RequireComponent(typeof(BoxCollider))]
public class EscaleraTrepable : MonoBehaviour
{
    [Tooltip("Altura mundial que deben alcanzar los pies para poder salir por arriba.")]
    public float AlturaSalida = 3.7f;

    private BoxCollider zona;

    // Los teletransportes no disparan OnTriggerExit, así que el jugador lo comprueba cada frame.
    // Cuenta si el centro (en planta) está dentro de la zona y la cápsula se solapa en altura.
    public bool Toca(Bounds limites)
    {
        if (zona == null) zona = GetComponent<BoxCollider>();
        if (zona == null || !zona.enabled || !isActiveAndEnabled) return false;
        Vector3 local = transform.InverseTransformPoint(limites.center);
        Vector3 mitad = zona.size * 0.5f;
        Vector3 d = local - zona.center;
        if (Mathf.Abs(d.x) > mitad.x || Mathf.Abs(d.z) > mitad.z) return false;
        Bounds caja = zona.bounds;
        return limites.min.y < caja.max.y && limites.max.y > caja.min.y;
    }

    void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other) => Entrar(other);
    void OnTriggerStay(Collider other) => Entrar(other);

    void OnTriggerExit(Collider other)
    {
        var jugador = other.GetComponentInParent<PlayerMovement>();
        if (jugador != null) jugador.SalirEscalera(this);
    }

    void OnDisable()
    {
        foreach (var jugador in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
            jugador.SalirEscalera(this);
    }

    private void Entrar(Collider other)
    {
        var jugador = other.GetComponentInParent<PlayerMovement>();
        if (jugador == null) return;
        if (Toca(other.bounds)) jugador.EntrarEscalera(this);
        else jugador.SalirEscalera(this);
    }

    void OnDrawGizmos()
    {
        var caja = GetComponent<BoxCollider>();
        if (caja == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(caja.center, caja.size);
    }
}
