
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class JugadorRecolectorHarold : MonoBehaviour
{
    [Header("Detección")]
    [SerializeField] private Camera camara;
    [SerializeField] private float distanciaInteraccion = 2.5f;
    [SerializeField] private LayerMask capasDetectables = ~0;

    [Header("Inventario")]
    [SerializeField] private InventarioJugador inventario;
    [SerializeField] private DefinicionObjeto[] recogiblesPorNombre;

    [Header("Notificaciones")]
    [SerializeField] private UIControladorNotificaciones notificaciones;

    [SerializeField] private ControladorAccesoHarold acceso;
    private System.Collections.Generic.List<CorreoLaptopHarold> correos;
    private CorreoLaptopHarold correoDetectado;
    private CorreoLaptopHarold correoAbierto;
    private const float AlcanceCorreo = 1.8f;

    private ControladorEquipamiento equipamiento;
    private EsconditeHarold escondite;
    private bool esconditeDetectado;
    private Vector3 lugarEscondite;
    private bool salidaBloqueada;
    private ObjetoInteractuable objetoDetectado;
    private bool lectorDetectado;
    [SerializeField] private GuionNivelHarold guion;
    [SerializeField] private PersecucionHarold persecucion;
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private SalidaHarold[] salidas;
    private SalidaHarold salidaDetectada;
    private SalidaHarold puertaTrabada;
    private string indicadorActual;

    public event Action<string> IndicadorCambiado;

    public bool PuedeManipularObjetos => isActiveAndEnabled &&
        (correoAbierto == null || !correoAbierto.CorreoAbierto) &&
        (escondite == null || !escondite.Oculto);

    void Awake()
    {
        equipamiento = GetComponent<ControladorEquipamiento>();
        escondite = GetComponent<EsconditeHarold>();
        if (camara == null)
            camara = GetComponentInChildren<Camera>();

        if (inventario == null)
            inventario = GetComponent<InventarioJugador>();

        ConfigurarRecogiblesPorNombre();
    }

    private void ConfigurarRecogiblesPorNombre()
    {
        if (recogiblesPorNombre == null || recogiblesPorNombre.Length == 0)
            return;

        int capa = LayerMask.NameToLayer("CapasDetectables");
        if (capa < 0)
            return;

        foreach (GameObject raiz in gameObject.scene.GetRootGameObjects())
        {
            foreach (Transform candidato in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (candidato.parent != null && candidato.parent.GetComponentInParent<ObjetoInteractuable>() != null)
                    continue;

                string nombre = candidato.name;
                int sufijo = nombre.IndexOf(" (", StringComparison.Ordinal);
                if (sufijo >= 0 && nombre.EndsWith(")", StringComparison.Ordinal))
                    nombre = nombre[..sufijo];

                foreach (DefinicionObjeto definicion in recogiblesPorNombre)
                {
                    if (definicion == null || !string.Equals(nombre, definicion.IdObjeto, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var recogible = candidato.GetComponent<ObjetoInteractuable>();
                    if (recogible == null)
                        recogible = candidato.gameObject.AddComponent<ObjetoInteractuable>();
                    recogible.AsignarDefinicionSiFalta(definicion);
                    AsegurarColliderRecogida(candidato, capa);
                    break;
                }
            }
        }
    }

    private void AsegurarColliderRecogida(Transform objeto, int capa)
    {
        foreach (Collider colision in objeto.GetComponentsInChildren<Collider>())
        {
            if (colision.enabled && !colision.isTrigger && (capasDetectables.value & (1 << colision.gameObject.layer)) != 0)
                return;
        }

        Renderer[] renderers = objeto.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds caja = new(objeto.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
        foreach (Renderer renderer in renderers)
        {
            Bounds b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                caja.Encapsulate(objeto.InverseTransformPoint(esquina));
            }
        }

        var zona = new GameObject("Collider de recogida", typeof(BoxCollider));
        zona.layer = capa;
        zona.transform.SetParent(objeto, false);
        BoxCollider collider = zona.GetComponent<BoxCollider>();
        collider.center = caja.center;
        collider.size = Vector3.Max(caja.size, Vector3.one * 0.01f);
        collider.isTrigger = true;
    }

    private void Start()
    {
        correos = CorreoLaptopHarold.BuscarEnEscena(gameObject.scene);
        if (energia == null)
            energia = Array.Find(FindObjectsByType<ControladorEnergiaHarold>(),
                controlador => controlador.gameObject.scene == gameObject.scene);

        if (salidas == null || salidas.Length == 0)
            salidas = Array.FindAll(FindObjectsByType<SalidaHarold>(),
                salida => salida.gameObject.scene == gameObject.scene);

        int registradas = 0;
        foreach (SalidaHarold salida in salidas)
        {
            if (salida == null)
                continue;

            salida.VincularEnergia(energia);
            registradas++;
            Debug.Log($"[Salidas Harold] {salida.name} registrada en {salida.transform.position}.", salida);
        }

        if (registradas != 2)
            Debug.LogWarning($"[Salidas Harold] Se registraron {registradas} de 2 puertas.", this);
    }

    void Update()
    {
        if (correoAbierto != null && correoAbierto.CorreoAbierto)
        {
            ActualizarIndicador(null);
            var teclado = Keyboard.current;
            if (!correoAbierto.EstaCerca(transform.position, AlcanceCorreo) ||
                (teclado != null && (teclado.eKey.wasPressedThisFrame || teclado.escapeKey.wasPressedThisFrame)))
            {
                correoAbierto.CerrarCorreo();
                correoAbierto.RecordarPista(guion);
            }
            return;
        }

        DetectarObjeto();

        if (PuedeManipularObjetos && Keyboard.current?.gKey.wasPressedThisFrame == true)
        {
            SoltarEquipado();
            return;
        }

        if (PuedeManipularObjetos && objetoDetectado != null &&
            (Mouse.current?.rightButton.wasPressedThisFrame == true || Keyboard.current?.eKey.wasPressedThisFrame == true))
        {
            IntentarRecoger();
            return;
        }

        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        if (salidaDetectada == null && energia != null && energia.SegundoAcechoActivo)
            RegistrarIntentoSinSalida();

        if (escondite != null && escondite.Oculto)
        {
            salidaBloqueada = !escondite.Salir();
            return;
        }

        if (esconditeDetectado)
        {
            escondite.Ocultarse(lugarEscondite);
            return;
        }

        if (salidaDetectada != null)
            IntentarSalir();
        else if (lectorDetectado)
        {
            EntradaInventario equipada = equipamiento != null ? equipamiento.ObjetoEquipado : null;
            acceso.UsarLector(equipada != null && inventario != null && inventario.Contiene(equipada) ? equipada : null);
            if (acceso.Abiertas)
                guion?.ReproducirDialogo(GuionNivelHarold.Momento.AccesoAutorizado);
        }
        else if (correoDetectado != null)
        {
            correoAbierto = correoDetectado;
            correoAbierto.Leer();
            guion?.RegistrarLectura(correoAbierto);
        }
    }

    public void ReiniciarIntentosSalida() => puertaTrabada = null;

    private bool LlaveEquipada()
    {
        EntradaInventario entrada = equipamiento != null ? equipamiento.ObjetoEquipado : null;
        return entrada != null && entrada.idObjeto == "Llaves" && inventario != null && inventario.Contiene(entrada);
    }

    private void RegistrarIntentoSinSalida()
    {
        foreach (SalidaHarold salida in salidas)
        {
            if (salida == null)
                continue;

            float distancia = Mathf.Sqrt(salida.DistanciaHorizontal(transform.position));
            if (distancia <= 12f)
                Debug.Log($"[Salidas Harold] E sin detectar {salida.name}. Distancia horizontal {distancia:F1} m, " +
                    $"jugador {transform.position}, puerta {salida.transform.position}.", salida);
        }
    }

    private void IntentarSalir()
    {
        Debug.Log($"[Salidas Harold] E en {salidaDetectada.name}. Apagón final: {salidaDetectada.PuedeAbrirse}, " +
            $"llave equipada: {LlaveEquipada()}.", salidaDetectada);
        if (persecucion != null && persecucion.JugadorCapturado)
            return;

        if (!salidaDetectada.PuedeAbrirse)
        {
            guion?.MostrarDialogoBreve("Tú: Aún tengo que cortar las tres fuentes de energía.");
            return;
        }

        if (!LlaveEquipada())
        {
            guion?.MostrarDialogoBreve("Tú: Tengo que equipar la llave maestra.");
            return;
        }

        if (puertaTrabada == null || puertaTrabada == salidaDetectada)
        {
            puertaTrabada = salidaDetectada;
            guion?.MostrarDialogoBreve("Tú: La puerta está trabada. Tengo que probar la otra salida.");
            return;
        }

        guion?.OcultarDialogo();
        persecucion?.DetenerAcecho();
        if (TryGetComponent(out PlayerMovement movimiento))
            movimiento.enabled = false;
        if (camara != null && camara.TryGetComponent(out Camara vista))
            vista.enabled = false;
        equipamiento.enabled = false;
        if (TryGetComponent(out ControladorAcciones acciones))
            acciones.enabled = false;
        ActualizarIndicador(null);
        guion?.CompletarEscape();
        salidaDetectada.Abrir();
        enabled = false;
    }

    void DetectarObjeto()
    {
        objetoDetectado = null;
        salidaDetectada = null;
        lectorDetectado = false;
        correoDetectado = null;
        esconditeDetectado = false;
        if (escondite != null && escondite.Oculto)
        {
            ActualizarIndicador(salidaBloqueada ? "E  ·  Reintentar salida" : "E  ·  Salir del escondite");
            return;
        }

        salidaBloqueada = false;
        Vector3 alturaJugador = TryGetComponent(out CharacterController cuerpo) ? cuerpo.bounds.center : transform.position;
        Ray vistaSalida = camara != null ? new Ray(camara.transform.position, camara.transform.forward) :
            new Ray(alturaJugador, transform.forward);
        float distanciaSalida = float.PositiveInfinity;
        foreach (SalidaHarold salida in salidas)
        {
            if (salida == null)
                continue;

            float distancia = salida.Distancia(alturaJugador, vistaSalida);
            if (distancia < distanciaSalida)
            {
                salidaDetectada = salida;
                distanciaSalida = distancia;
            }
        }

        if (salidaDetectada != null)
        {
            ActualizarIndicador(salidaDetectada.PuedeAbrirse && LlaveEquipada() ? "E  ·  Abrir salida" : "E  ·  Revisar salida");
            return;
        }

        if (escondite != null && escondite.BuscarLugar(out lugarEscondite))
        {
            esconditeDetectado = true;
            ActualizarIndicador("E  ·  Esconderse");
            return;
        }

        if (camara == null)
        {
            ActualizarIndicador(null);
            return;
        }

        Ray rayo = new Ray(camara.transform.position, camara.transform.forward);
        lectorDetectado = acceso != null && acceso.DetectarLector(rayo, distanciaInteraccion);
        if (lectorDetectado)
        {
            ActualizarIndicador("E  ·  Presentar tarjeta");
            return;
        }

        if (Physics.Raycast(rayo, out RaycastHit impacto, distanciaInteraccion, capasDetectables,
            QueryTriggerInteraction.Collide))
        {
            ObjetoInteractuable objeto = impacto.collider.GetComponentInParent<ObjetoInteractuable>();
            if (objeto != null && objeto.Recolectable)
                objetoDetectado = objeto;
        }

        if (objetoDetectado != null)
        {
            ActualizarIndicador("E / Clic derecho  ·  Recoger " + objetoDetectado.NombreObjeto);
            return;
        }

        float distanciaCorreo = AlcanceCorreo * AlcanceCorreo;
        foreach (CorreoLaptopHarold correo in correos)
        {
            if (correo == null || !correo.PuedeResaltar)
                continue;

            float distancia = correo.DistanciaCuadrada(transform.position);
            if (distancia > distanciaCorreo)
                continue;

            correoDetectado = correo;
            distanciaCorreo = distancia;
        }

        if (correoDetectado != null)
        {
            ActualizarIndicador(correoDetectado.IndicadorLectura);
            return;
        }

        ActualizarIndicador(null);
    }

    private void ActualizarIndicador(string mensaje)
    {
        if (indicadorActual == mensaje)
            return;

        indicadorActual = mensaje;
        IndicadorCambiado?.Invoke(mensaje);
    }

    private void SoltarEquipado()
    {
        EntradaInventario entrada = equipamiento != null ? equipamiento.ObjetoEquipado : null;
        GameObject prefab = entrada?.definicion?.PrefabVisual;
        int capa = LayerMask.NameToLayer("CapasDetectables");
        if (prefab == null || inventario == null || !inventario.Contiene(entrada) || capa < 0)
            return;

        Vector3 origen = transform.position + Vector3.up * 0.5f;
        Vector3 frente = transform.forward;
        int entorno = ~(1 << gameObject.layer);
        if (Physics.Raycast(origen, frente, 1f, entorno, QueryTriggerInteraction.Ignore) ||
            !Physics.Raycast(origen + frente, Vector3.down, out RaycastHit suelo, 3f, entorno, QueryTriggerInteraction.Ignore))
            return;

        GameObject objeto = Instantiate(prefab, suelo.point, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(objeto, gameObject.scene);
        Renderer[] partes = objeto.GetComponentsInChildren<Renderer>();
        if (partes.Length == 0 || !inventario.QuitarCantidad(entrada, 1))
        {
            Destroy(objeto);
            return;
        }

        float baseVisual = partes[0].bounds.min.y;
        foreach (Renderer parte in partes)
            baseVisual = Mathf.Min(baseVisual, parte.bounds.min.y);
        objeto.transform.position += Vector3.up * (suelo.point.y - baseVisual + 0.025f);
        foreach (Collider colision in objeto.GetComponentsInChildren<Collider>())
            colision.enabled = false;

        ObjetoInteractuable recogible = objeto.GetComponent<ObjetoInteractuable>();
        if (recogible == null)
            recogible = objeto.AddComponent<ObjetoInteractuable>();
        recogible.ConfigurarUnidadSoltada(entrada.definicion);
        AsegurarColliderRecogida(objeto.transform, capa);
        guion?.RegistrarRecogible(recogible);
        foreach (ControladorBrilloHarold brillo in FindObjectsByType<ControladorBrilloHarold>())
            if (brillo.gameObject.scene == gameObject.scene)
                brillo.RegistrarRecogible(recogible);
        notificaciones?.Mostrar("Soltaste: " + entrada.nombre, entrada.icono);
    }

    void IntentarRecoger()
    {
        if (inventario == null || objetoDetectado == null)
            return;

        ObjetoInteractuable objeto = objetoDetectado;

        string pista = objeto.IdObjeto switch
        {
            "Adrenalina" => "Con clic izquierdo me moveré más rápido hasta salir del edificio.",
            "BotellaPildoras" => "Si las tomo con clic izquierdo, me sentiré mejor.",
            "Pan" => "Si lo como con clic izquierdo, recuperaré fuerzas.",
            _ => null
        };
        string mensaje = "Has encontrado: " + objeto.NombreObjeto;
        if (pista != null)
            mensaje += "\n" + pista;
        Sprite icono = objeto.Icono;

        if (inventario.AgregarObjeto(objeto))
        {
            objeto.Recoger();

            objetoDetectado = null;
            ActualizarIndicador(null);

            if (notificaciones != null)
            {
                notificaciones.Mostrar(mensaje, icono, pista != null ? 4f : null);
            }

            inventario.MostrarInventario();
        }
    }

    void OnDisable()
    {
        if (correoAbierto != null) correoAbierto.CerrarCorreo();
        objetoDetectado = null;
        ActualizarIndicador(null);
    }
}
