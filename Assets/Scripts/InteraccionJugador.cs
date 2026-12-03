using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class InteraccionJugador : MonoBehaviour
{
    public BrazosPrimeraPersona brazos;
    public Transform jugador;
    public LayerMask capasInteractuables = ~0;
    [Min(0.1f)] public float distancia = 1.8f;
    [Min(0f)] public float fuerzaPuerta = 3f;
    public bool mostrarIndicador = true;
    private ObjetoRecogible objeto;
    private Rigidbody puerta;
    private PuertaBatiente puertaBatiente;
    private EntradaEscalera entradaEscalera;
    private Mundo1.PuertaSeguroMundo1 puertaBloqueada;
    private RaycastHit contacto;
    private Coroutine recogidaPendiente;
    private GUIStyle estilo;

    private void Update()
    {
        BuscarObjetivo();
        if (Cursor.lockState == CursorLockMode.Locked && Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame) IntentarInteractuar();
    }

    private void BuscarObjetivo()
    {
        objeto = null;
        puerta = null;
        puertaBatiente = null;
        entradaEscalera = null;
        puertaBloqueada = null;
        entradaEscalera = BuscarEntradaEscalera();
        if (entradaEscalera != null) return;
        // El primer impacto bloquea la interacción: no permite recoger a través de paredes.
        // Se ignora la propia cápsula del jugador (la cámara queda justo encima al mirar abajo).
        if (!RaycastSinJugador(transform.position, transform.forward, distancia, capasInteractuables, jugador, out contacto)) return;
        objeto = contacto.collider.GetComponentInParent<ObjetoRecogible>();
        var seguro = contacto.collider.GetComponentInParent<Mundo1.PuertaSeguroMundo1>();
        if (seguro != null && seguro.EstaBloqueada)
        {
            puertaBloqueada = seguro;
            return;
        }
        puertaBatiente = contacto.collider.GetComponentInParent<PuertaBatiente>();
        if (puertaBatiente != null) return;
        var entrada = contacto.collider.GetComponent<EntradaEscalera>();
        if (entrada != null)
        {
            var movimiento = jugador != null ? jugador.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();
            if (entrada.PuedeBajar(movimiento)) entradaEscalera = entrada;
            return;
        }
        Rigidbody body = contacto.rigidbody;
        if (body != null && !body.isKinematic && body.GetComponent<HingeJoint>() != null) puerta = body;
    }

    // La boca de una escalera es un trigger (no debe frenar al jugador): se busca aparte,
    // atravesando otros triggers pero deteniéndose en el primer objeto sólido.
    private EntradaEscalera BuscarEntradaEscalera()
    {
        var impactos = Physics.RaycastAll(transform.position, transform.forward, distancia + 0.8f,
            capasInteractuables, QueryTriggerInteraction.Collide);
        System.Array.Sort(impactos, (a, b) => a.distance.CompareTo(b.distance));
        PlayerMovement movimiento = null;
        foreach (var h in impactos)
        {
            if (jugador != null && h.transform.IsChildOf(jugador)) continue;
            var entrada = h.collider.GetComponent<EntradaEscalera>();
            if (entrada != null)
            {
                if (movimiento == null)
                    movimiento = jugador != null ? jugador.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();
                return entrada.PuedeBajar(movimiento) ? entrada : null;
            }
            if (!h.collider.isTrigger) return null;
        }
        return null;
    }

    // Primer impacto que no pertenece al jugador.
    public static bool RaycastSinJugador(Vector3 origen, Vector3 direccion, float distancia, LayerMask capas,
        Transform jugador, out RaycastHit impacto)
    {
        impacto = default;
        var impactos = Physics.RaycastAll(origen, direccion, distancia, capas, QueryTriggerInteraction.Ignore);
        float mejor = float.MaxValue;
        bool encontrado = false;
        foreach (var h in impactos)
        {
            if (jugador != null && h.transform.IsChildOf(jugador)) continue;
            if (h.distance < mejor)
            {
                mejor = h.distance;
                impacto = h;
                encontrado = true;
            }
        }
        return encontrado;
    }

    public bool IntentarInteractuar()
    {
        BuscarObjetivo();
        if (puertaBloqueada != null)
        {
            puertaBloqueada.NotificarIntentoSalida();
            return false;
        }
        if (brazos == null || brazos.Ocupado || recogidaPendiente != null) return false;
        if (objeto != null && objeto.isActiveAndEnabled && !objeto.Recogido)
        {
            if (!brazos.Recoger()) return false;
            recogidaPendiente = StartCoroutine(RecogerAlContacto(objeto));
            return true;
        }
        if (entradaEscalera != null)
        {
            var movimiento = jugador != null ? jugador.GetComponent<PlayerMovement>() : GetComponentInParent<PlayerMovement>();
            entradaEscalera.Bajar(movimiento);
            return true;
        }
        if (puertaBatiente != null)
        {
            if (!brazos.Empujar()) return false;
            puertaBatiente.Alternar(jugador != null ? jugador.position : transform.position);
            return true;
        }
        if (puerta == null || !brazos.Empujar()) return false;
        puerta.AddForceAtPosition(transform.forward * fuerzaPuerta, contacto.point, ForceMode.Impulse);
        return true;
    }

    private IEnumerator RecogerAlContacto(ObjetoRecogible objetivo)
    {
        yield return new WaitForSeconds(brazos.TiempoContacto);
        BuscarObjetivo();
        if (objetivo != null && objeto == objetivo && objetivo.isActiveAndEnabled && !objetivo.Recogido)
            objetivo.Recoger();
        recogidaPendiente = null;
    }

    private void OnDisable()
    {
        if (recogidaPendiente != null) StopCoroutine(recogidaPendiente);
        recogidaPendiente = null;
        objeto = null;
        puerta = null;
        puertaBatiente = null;
        entradaEscalera = null;
        puertaBloqueada = null;
    }

    private void OnGUI()
    {
        if (!mostrarIndicador || Cursor.lockState != CursorLockMode.Locked) return;
        if (estilo == null) estilo = new GUIStyle(GUI.skin.label)
        { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
        GUI.Label(new Rect(Screen.width / 2f - 8, Screen.height / 2f - 8, 16, 16), "·", estilo);
        if (brazos == null || brazos.Ocupado) return;
        string texto = objeto != null
            ? "E · Recoger " + objeto.nombreObjeto
            : puertaBloqueada != null
                ? puertaBloqueada.TextoIndicador
                : entradaEscalera != null ? entradaEscalera.texto
                : puertaBatiente != null ? puertaBatiente.TextoIndicador
                : puerta != null ? "E · Empujar" : "";
        if (!string.IsNullOrEmpty(texto))
        {
            GUI.Label(new Rect(Screen.width / 2f - 220, Screen.height / 2f + 25, 440, 30), texto, estilo);
        }
    }
}
