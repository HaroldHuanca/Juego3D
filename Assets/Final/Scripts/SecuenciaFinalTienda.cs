using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(120)]
public sealed class SecuenciaFinalTienda : MonoBehaviour
{
    private const float DistanciaRadio = 2f;
    private const int FusiblesNecesarios = 3;
    private static readonly int ColorEmision = Shader.PropertyToID("_EmissionColor");

    private enum Fase { Radio, Comunicado, Apagon, Cabana, Bunker, Restaurando, Cierre, Parada, BusLlegando, Bus, Viaje }

    [Header("Escena")]
    [SerializeField] private Camera vista;
    [SerializeField] private Transform jugador, salida, puntoAparicion, silueta, escapeSilueta;
    [SerializeField] private Collider radio, reloj;
    [SerializeField] private Light[] lucesTienda;
    [Tooltip("Se apagan al empezar y no vuelven a encenderse (al restaurar la energía no se encienden luces nuevas).")]
    [SerializeField] private Light[] lucesRegreso;
    [SerializeField] private Renderer[] emisivosTienda;
    [SerializeField] private ReflectionProbe reflejosTienda;
    [SerializeField] private Light linterna, contraluzSilueta;
    [SerializeField] private GameObject papel;
    [SerializeField] private TextMesh horaReloj, horaPapel;

    [Header("Cabaña")]
    [SerializeField] private Collider nota;
    [SerializeField, TextArea(4, 10)] private string textoNota =
        "«Si se va la luz, no esperes a nadie. La energía vuelve desde el búnker, al este, pasando los árboles. " +
        "Faltan fusibles: los saqué para que no lo encendieran. Están ahí abajo, donde los dejé.\n" +
        "No hables con lo que esté en las literas.\n— R.»";
    [SerializeField] private Collider llave;
    [SerializeField] private LamparaAceite lamparaMesa;

    [Header("Búnker")]
    [SerializeField] private Collider escotilla;
    [SerializeField] private Transform tapaEscotilla;
    [SerializeField] private Vector3 escotillaAbierta;
    [Tooltip("Boca del pozo: solo se puede bajar con E cuando la escotilla está abierta.")]
    [SerializeField] private EntradaEscalera entradaEscalera;
    [SerializeField] private Collider[] fusibles;
    [SerializeField] private Collider cajaFusibles;
    [SerializeField] private Transform tapaCaja;
    [SerializeField] private Vector3 tapaCajaAbierta;
    [Tooltip("Fusibles dentro de la caja: ocultos hasta que el jugador los coloca.")]
    [SerializeField] private GameObject[] fusiblesEnCaja;
    [SerializeField] private Transform palanca;
    [SerializeField] private Vector3 palancaArriba;
    [SerializeField] private Renderer pilotoFalla, pilotoSuministro;

    [Header("Apagón gradual")]
    [SerializeField, TextArea(2, 4)] private string avisoInicial =
        "La música se corta un instante: «…aviso importante a la población…».\nAcércate a la radio del mostrador para escucharlo.";
    [Tooltip("Criatura de pie detrás de la puerta del mostrador; se ve entre los parpadeos.")]
    [SerializeField] private Transform monstruoMostrador;
    [SerializeField] private AudioSource vozMonstruo;

    [Header("Bus")]
    [SerializeField] private Transform bus;
    [Tooltip("Colliders del bus que se miran para subir.")]
    [SerializeField] private Collider cuerpoBus;
    [SerializeField] private Transform[] ruedasBus;
    [SerializeField] private Transform[] puertasBus;
    [SerializeField] private Transform busInicio, busParada, busFin;
    [Tooltip("Pose del jugador sentado (hijo del bus).")]
    [SerializeField] private Transform asientoBus;
    [SerializeField] private AudioSource motorBus, impresoraBus;
    [SerializeField] private GameObject boleto;
    [SerializeField] private TextMesh horaBoleto;
    [SerializeField, TextArea(2, 4)] private string fraseConductor =
        "Qué raro… según la máquina, usted ya subió esta noche.";

    [Header("Audio y comunicado")]
    [SerializeField] private AudioSource musica, altavoz, sonido, ruidoDetras;
    [SerializeField] private AudioClip[] comunicado;
    [SerializeField, TextArea(2, 5)] private string[] subtitulos;
    [SerializeField] private AudioClip estatico, apagon, pasos, cerrojo, tapaMetal, arranque, impresion;
    [SerializeField] private AudioClip respiracion, grito;

    private Fase fase;
    private bool[] lucesIniciales;
    private MaterialPropertyBlock[] emisionesIniciales;
    private LightmapData[] mapasIniciales;
    private LightProbes sondasIniciales;
    private bool reflejosTiendaActivos;
    private Camara movimientoVista;
    private float ambienteInicial, reflejoInicial;
    private float hastaMensaje;
    private bool vioSilueta, notaLeida, tieneLlave, escotillaAbiertaYa, cajaAbierta, energia, fin;
    private float fundido;
    private bool mostrarFin;
    private Vector3[] puertasCerradas;
    private int fusiblesRecogidos, fusiblesColocados;
    private string mensaje, accion;
    private int minutoMostrado = -1;
    private MaterialPropertyBlock bloquePiloto;

    private void Start()
    {
        movimientoVista = vista.GetComponent<Camara>();
        bloquePiloto = new MaterialPropertyBlock();
        if (silueta != null) silueta.gameObject.SetActive(false);
        if (contraluzSilueta != null) contraluzSilueta.enabled = false;
        if (linterna != null) linterna.enabled = false;
        foreach (Light luz in lucesRegreso) if (luz != null) luz.enabled = false;
        foreach (GameObject f in fusiblesEnCaja) if (f != null) f.SetActive(false);
        if (monstruoMostrador != null) monstruoMostrador.gameObject.SetActive(false);
        if (entradaEscalera != null) entradaEscalera.habilitada = false;
        if (bus != null) bus.gameObject.SetActive(false);
        if (boleto != null) boleto.SetActive(false);
        if (puertasBus != null)
        {
            puertasCerradas = new Vector3[puertasBus.Length];
            for (int i = 0; i < puertasBus.Length; i++)
                if (puertasBus[i] != null) puertasCerradas[i] = puertasBus[i].localPosition;
        }
        Piloto(pilotoSuministro, Color.black);
        if (musica != null && musica.clip != null) musica.Play();
        StartCoroutine(AvisoInicial());
    }

    // Un corte breve de la música con estática deja claro que la radio tiene algo que decir.
    private IEnumerator AvisoInicial()
    {
        yield return new WaitForSeconds(1.5f);
        if (fase != Fase.Radio) yield break;
        if (musica != null) musica.Pause();
        Sonar(altavoz, estatico);
        yield return new WaitForSeconds(0.9f);
        if (fase != Fase.Radio) yield break;
        if (altavoz != null) altavoz.Stop();
        if (musica != null) musica.UnPause();
        Mostrar(avisoInicial, 12);
    }

    private void Update()
    {
        if (fase == Fase.Radio && radio != null &&
            (jugador.position - radio.bounds.center).sqrMagnitude <= DistanciaRadio * DistanciaRadio)
        {
            StartCoroutine(Comunicado());
        }

        if (!fin)
        {
            var ahora = System.DateTime.Now;
            if (ahora.Minute != minutoMostrado)
            {
                minutoMostrado = ahora.Minute;
                horaReloj.text = ahora.ToString("HH:mm");
            }
        }

        if (fase == Fase.Apagon && salida.InverseTransformPoint(jugador.position).z > 0)
        {
            fase = Fase.Cabana;
            ruidoDetras.Stop();
            movimientoVista.EstablecerTemblorPersecucion(0);
            if (linterna != null) linterna.enabled = true;
            Mostrar("Tal vez debería revisar el generador.", 5);
        }

        if (fase == Fase.Cabana && !vioSilueta && puntoAparicion != null && silueta != null &&
            Vector3.Distance(jugador.position, puntoAparicion.position) < 2.6f)
        {
            vioSilueta = true;
            StartCoroutine(Aparicion());
        }

        // Piloto de falla parpadeando mientras no haya energía.
        if (!energia) Piloto(pilotoFalla, Mathf.Repeat(Time.time, 1.2f) < 0.6f ? new Color(3f, 0.15f, 0.08f) : Color.black);

        accion = null;
        if (Keyboard.current == null || Cursor.lockState != CursorLockMode.Locked || fin) return;
        if (!InteraccionJugador.RaycastSinJugador(vista.transform.position, vista.transform.forward,
                3.2f, ~0, jugador, out RaycastHit impacto)) return;

        ProcesarObjetivo(impacto.collider, Keyboard.current.eKey.wasPressedThisFrame);
    }

    // Decide qué acción ofrece el objeto mirado y la ejecuta si el jugador pulsa E.
    private void ProcesarObjetivo(Collider objetivo, bool usar)
    {
        bool trasApagon = fase >= Fase.Cabana;

        if (objetivo == nota)
        {
            accion = "E · Leer nota";
            if (usar)
            {
                notaLeida = true;
                Mostrar(textoNota, 14);
            }
        }
        else if (objetivo == llave && trasApagon && !tieneLlave)
        {
            accion = "E · Tomar llave";
            if (usar)
            {
                tieneLlave = true;
                llave.gameObject.SetActive(false);
                if (lamparaMesa != null) lamparaMesa.Apagar();
                Mostrar(notaLeida ? "La llave del búnker." : "Una llave… hay una nota al lado.", 4);
            }
        }
        else if (objetivo == escotilla && !escotillaAbiertaYa)
        {
            if (!tieneLlave) accion = "Cerrada con candado";
            else
            {
                accion = "E · Abrir la escotilla";
                if (usar)
                {
                    escotillaAbiertaYa = true;
                    fase = Fase.Bunker;
                    Sonar(sonido, cerrojo);
                    StartCoroutine(Girar(tapaEscotilla, Quaternion.Euler(escotillaAbierta), 1.4f));
                    if (entradaEscalera != null) entradaEscalera.habilitada = true;
                    Mostrar("Las luces de emergencia todavía funcionan.", 4);
                }
            }
        }
        else if (EsFusibleSuelto(objetivo))
        {
            accion = "E · Tomar fusible";
            if (usar)
            {
                objetivo.gameObject.SetActive(false);
                fusiblesRecogidos++;
                Mostrar("Fusible " + fusiblesRecogidos + "/" + FusiblesNecesarios, 2.5f);
            }
        }
        else if (objetivo == cajaFusibles && !energia)
        {
            InteractuarCaja(usar);
        }
        else if (fase == Fase.Cierre && objetivo == reloj)
        {
            accion = "E · Fichar salida";
            if (usar)
            {
                Sonar(sonido, impresion);
                horaPapel.text = horaReloj.text;
                papel.SetActive(true);
                Mostrar("Turno cerrado. El último bus ya viene: espéralo en la parada de la carretera, hacia el norte.", 7);
                // Sale ya, así llega a la parada mientras el jugador camina hacia ella.
                if (bus != null) StartCoroutine(LlegaBus());
                else fase = Fase.Parada;
            }
        }
        else if (fase == Fase.Bus && EsDelBus(objetivo))
        {
            accion = "E · Subir al bus";
            if (usar) StartCoroutine(Viaje());
        }
    }

    private bool EsDelBus(Collider c)
    {
        return c != null && bus != null && (c == cuerpoBus || c.transform.IsChildOf(bus));
    }

    private IEnumerator LlegaBus()
    {
        fase = Fase.BusLlegando;
        bus.SetPositionAndRotation(busInicio.position, busInicio.rotation);
        bus.gameObject.SetActive(true);
        if (motorBus != null) { motorBus.pitch = 0.7f; Sonar(motorBus, arranque); }
        // Frena al acercarse a la parada.
        yield return MoverBus(busInicio, busParada, 7f, false);
        yield return MoverPuertas(true);
        fase = Fase.Bus;
    }

    private IEnumerator Viaje()
    {
        fase = Fase.Viaje;
        mensaje = null;
        // El jugador se sienta: sin control de movimiento, solo puede mirar alrededor.
        var movimiento = jugador.GetComponent<PlayerMovement>();
        if (movimiento != null) movimiento.enabled = false;
        var control = jugador.GetComponent<CharacterController>();
        if (control != null) control.enabled = false;
        if (linterna != null) linterna.enabled = false;
        jugador.SetParent(asientoBus, false);
        jugador.localPosition = Vector3.zero;
        jugador.localRotation = Quaternion.identity;
        movimientoVista.SincronizarRotacionVertical(4f);

        yield return new WaitForSeconds(0.6f);
        yield return MoverPuertas(false);
        if (motorBus != null) { motorBus.pitch = 0.8f; Sonar(motorBus, arranque); }
        StartCoroutine(MoverBus(busParada, busFin, 14f, true));

        // La impresora del conductor suena igual que el reloj de fichar.
        yield return new WaitForSeconds(3f);
        if (impresoraBus != null && impresion != null) impresoraBus.PlayOneShot(impresion);
        yield return new WaitForSeconds(2.2f);
        if (boleto != null)
        {
            if (horaBoleto != null) horaBoleto.text = horaPapel != null ? horaPapel.text : horaReloj.text;
            // Orienta el boleto para que el texto quede de frente y legible, inclinado como un papel en la mano.
            Quaternion textoRelativo = horaBoleto != null
                ? Quaternion.Inverse(boleto.transform.rotation) * horaBoleto.transform.rotation
                : Quaternion.identity;
            boleto.transform.SetParent(vista.transform, false);
            boleto.transform.localPosition = new Vector3(0.05f, -0.13f, 0.4f);
            boleto.transform.localRotation = Quaternion.Euler(38f, 6f, -4f) * Quaternion.Inverse(textoRelativo);
            boleto.SetActive(true);
        }
        Mostrar("Conductor: «" + fraseConductor + "»", 6.5f);
        yield return new WaitForSeconds(6.5f);

        // Fundido a negro y fin.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.5f)
        {
            fundido = t;
            yield return null;
        }
        fundido = 1f;
        fin = true;
        mostrarFin = true;
    }

    // Mueve el bus entre dos poses haciendo girar las ruedas. 'acelerando' = arranca;
    // si no, frena al llegar.
    private IEnumerator MoverBus(Transform desde, Transform hasta, float duracion, bool acelerando)
    {
        float distancia = Vector3.Distance(desde.position, hasta.position);
        Vector3 anterior = desde.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracion)
        {
            float p = acelerando ? t * t : 1f - (1f - t) * (1f - t);
            bus.SetPositionAndRotation(Vector3.Lerp(desde.position, hasta.position, p),
                Quaternion.Slerp(desde.rotation, hasta.rotation, p));
            float avance = Vector3.Distance(anterior, bus.position);
            anterior = bus.position;
            if (ruedasBus != null)
                foreach (Transform rueda in ruedasBus)
                    if (rueda != null) rueda.Rotate(0f, 0f, -avance / 0.485f * Mathf.Rad2Deg, Space.Self);
            yield return null;
        }
        bus.SetPositionAndRotation(hasta.position, hasta.rotation);
    }

    // Puertas de tipo "plug": salen un poco hacia afuera y se deslizan a lo largo del costado.
    private IEnumerator MoverPuertas(bool abrir)
    {
        if (puertasBus == null || puertasCerradas == null) yield break;
        Sonar(sonido, tapaMetal);
        for (float t = 0f; t <= 1f; t += Time.deltaTime / 0.6f)
        {
            float p = Mathf.SmoothStep(0f, 1f, abrir ? t : 1f - t);
            for (int i = 0; i < puertasBus.Length; i++)
            {
                if (puertasBus[i] == null) continue;
                // Las hojas pares van hacia el frente y las impares hacia atrás.
                float lado = i % 2 == 0 ? 1f : -1f;
                puertasBus[i].localPosition = puertasCerradas[i] + new Vector3(lado * 0.6f * p, 0f, -0.12f * p);
            }
            yield return null;
        }
    }

    private void InteractuarCaja(bool usar)
    {
        if (!cajaAbierta)
        {
            accion = "E · Abrir caja de fusibles";
            if (!usar) return;
            cajaAbierta = true;
            Sonar(sonido, tapaMetal);
            if (tapaCaja != null) StartCoroutine(Girar(tapaCaja, Quaternion.Euler(tapaCajaAbierta), 0.6f));
            int faltan = FusiblesNecesarios - fusiblesRecogidos;
            Mostrar(faltan > 0 ? "Faltan " + FusiblesNecesarios + " fusibles." : "Tengo los fusibles.", 4);
            return;
        }
        if (fusiblesColocados < FusiblesNecesarios)
        {
            if (fusiblesRecogidos > fusiblesColocados)
            {
                accion = "E · Colocar fusibles";
                if (!usar) return;
                for (int i = fusiblesColocados; i < fusiblesRecogidos && i < fusiblesEnCaja.Length; i++)
                    if (fusiblesEnCaja[i] != null) fusiblesEnCaja[i].SetActive(true);
                fusiblesColocados = fusiblesRecogidos;
                Sonar(sonido, cerrojo);
                int faltan = FusiblesNecesarios - fusiblesColocados;
                Mostrar(faltan == 0 ? "Ya están todos. Ahora la palanca."
                    : faltan == 1 ? "Falta 1 fusible." : "Faltan " + faltan + " fusibles.", 3);
            }
            else
            {
                int faltan = FusiblesNecesarios - fusiblesColocados;
                accion = faltan == 1 ? "Falta 1 fusible" : "Faltan " + faltan + " fusibles";
            }
            return;
        }
        accion = "E · Subir palanca";
        if (usar) StartCoroutine(RestaurarCorriente());
    }

    private bool EsFusibleSuelto(Collider c)
    {
        if (c == null || fusibles == null) return false;
        foreach (Collider f in fusibles)
            if (f == c && f.gameObject.activeInHierarchy) return true;
        return false;
    }

    private IEnumerator Comunicado()
    {
        fase = Fase.Comunicado;
        mensaje = null;
        musica.Pause();
        Sonar(altavoz, estatico);
        yield return new WaitForSeconds(0.65f);
        for (int i = 0; i < subtitulos.Length; i++)
        {
            AudioClip clip = i < comunicado.Length ? comunicado[i] : null;
            float duracion = clip != null ? clip.length : 3f;
            Mostrar(subtitulos[i], duracion + 0.08f);
            Sonar(altavoz, clip);
            yield return new WaitForSeconds(duracion + 0.12f);
        }
        altavoz.Stop();
        mensaje = null;
        yield return ApagonGradual();
        fase = Fase.Apagon;
        movimientoVista.EstablecerTemblorPersecucion(1);
        Sonar(ruidoDetras, pasos, true);
    }

    // Dos parpadeos: en el primero aparece la criatura en la puerta; en la oscuridad del
    // segundo la vista gira hacia ella, el destello la muestra de frente gritando y se va la luz.
    // La criatura se queda en la puerta.
    private IEnumerator ApagonGradual()
    {
        CapturarEstadoTienda();
        Sonar(sonido, apagon);

        // Primer parpadeo.
        AplicarLuzTienda(false);
        if (monstruoMostrador != null)
        {
            monstruoMostrador.gameObject.SetActive(true);
            if (vozMonstruo != null && respiracion != null)
            {
                vozMonstruo.clip = respiracion;
                vozMonstruo.loop = true;
                vozMonstruo.Play();
            }
        }
        yield return new WaitForSeconds(0.15f);
        AplicarLuzTienda(true);
        yield return new WaitForSeconds(0.6f);

        // Segundo parpadeo y el grito.
        float fovInicial = vista.fieldOfView;
        AplicarLuzTienda(false);
        if (monstruoMostrador != null && movimientoVista != null)
            StartCoroutine(movimientoVista.RutinaZoomHaciaObjetivo(monstruoMostrador, fovInicial * 0.85f, 0.35f));
        yield return new WaitForSeconds(0.35f);
        AplicarLuzTienda(true);
        if (vozMonstruo != null && grito != null)
        {
            vozMonstruo.loop = false;
            vozMonstruo.Stop();
            vozMonstruo.PlayOneShot(grito);
        }
        yield return new WaitForSeconds(0.45f);
        AplicarLuzTienda(false);
        if (movimientoVista != null) movimientoVista.RestaurarFOV(fovInicial, 0.5f);
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator Aparicion()
    {
        silueta.gameObject.SetActive(true);
        if (contraluzSilueta != null) contraluzSilueta.enabled = true;
        yield return new WaitForSeconds(1.25f);
        if (escapeSilueta != null)
        {
            Vector3 inicio = silueta.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 1.15f)
            {
                silueta.position = Vector3.Lerp(inicio, escapeSilueta.position, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
        }
        silueta.gameObject.SetActive(false);
        if (contraluzSilueta != null) contraluzSilueta.enabled = false;
    }

    private IEnumerator RestaurarCorriente()
    {
        fase = Fase.Restaurando;
        energia = true;
        if (palanca != null) StartCoroutine(Girar(palanca, Quaternion.Euler(palancaArriba), 0.35f));
        yield return new WaitForSeconds(0.35f);
        Sonar(sonido, arranque);
        Piloto(pilotoFalla, Color.black);
        Piloto(pilotoSuministro, new Color(0.3f, 3f, 0.5f));
        // No se encienden luces nuevas: las del búnker solo dejan de parpadear.
        LuzEmergencia.EstabilizarTodas(cajaFusibles != null ? cajaFusibles.bounds.center : jugador.position);
        // Con la energía de vuelta, la criatura ya no está en la puerta del mostrador.
        if (vozMonstruo != null) vozMonstruo.Stop();
        if (monstruoMostrador != null) monstruoMostrador.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.2f);
        RestaurarIluminacion();
        if (musica != null) musica.UnPause();
        Mostrar("Volvió la energía. Regresa a la tienda y ficha tu salida.", 6);
        fase = Fase.Cierre;
    }

    // Guarda una sola vez cómo está iluminada la tienda para poder apagarla y volver a encenderla.
    private void CapturarEstadoTienda()
    {
        if (lucesIniciales != null) return;
        lucesIniciales = new bool[lucesTienda.Length];
        for (int i = 0; i < lucesTienda.Length; i++)
            if (lucesTienda[i] != null) lucesIniciales[i] = lucesTienda[i].enabled;
        mapasIniciales = LightmapSettings.lightmaps;
        sondasIniciales = LightmapSettings.lightProbes;
        if (reflejosTienda != null) reflejosTiendaActivos = reflejosTienda.enabled;
        emisionesIniciales = new MaterialPropertyBlock[emisivosTienda.Length];
        for (int i = 0; i < emisivosTienda.Length; i++)
        {
            if (emisivosTienda[i] == null) continue;
            emisionesIniciales[i] = new MaterialPropertyBlock();
            emisivosTienda[i].GetPropertyBlock(emisionesIniciales[i]);
        }
        ambienteInicial = RenderSettings.ambientIntensity;
        reflejoInicial = RenderSettings.reflectionIntensity;
    }

    // Enciende o apaga toda la iluminación de la tienda: luces, lightmaps, sondas, emisivos y ambiente.
    private void AplicarLuzTienda(bool encendida)
    {
        if (lucesIniciales == null) return;
        for (int i = 0; i < lucesTienda.Length; i++)
            if (lucesTienda[i] != null) lucesTienda[i].enabled = encendida && lucesIniciales[i];
        LightmapSettings.lightmaps = encendida ? mapasIniciales : System.Array.Empty<LightmapData>();
        LightmapSettings.lightProbes = encendida ? sondasIniciales : null;
        if (reflejosTienda != null) reflejosTienda.enabled = encendida && reflejosTiendaActivos;
        var sinEmision = new MaterialPropertyBlock();
        for (int i = 0; i < emisivosTienda.Length; i++)
        {
            Renderer superficie = emisivosTienda[i];
            if (superficie == null) continue;
            if (encendida)
            {
                var original = emisionesIniciales[i];
                superficie.SetPropertyBlock(original == null || original.isEmpty ? null : original);
            }
            else
            {
                superficie.GetPropertyBlock(sinEmision);
                sinEmision.SetColor(ColorEmision, Color.black);
                superficie.SetPropertyBlock(sinEmision);
            }
        }
        RenderSettings.ambientIntensity = encendida ? ambienteInicial : ambienteInicial * 0.42f;
        RenderSettings.reflectionIntensity = encendida ? reflejoInicial : reflejoInicial * 0.42f;
    }

    private void RestaurarIluminacion() => AplicarLuzTienda(true);

    private void Piloto(Renderer piloto, Color emision)
    {
        if (piloto == null) return;
        piloto.GetPropertyBlock(bloquePiloto);
        bloquePiloto.SetColor(ColorEmision, emision);
        piloto.SetPropertyBlock(bloquePiloto);
    }

    private static IEnumerator Girar(Transform objeto, Quaternion destino, float duracion)
    {
        Quaternion inicio = objeto.localRotation;
        for (float t = 0; t < 1; t += Time.deltaTime / duracion)
        {
            objeto.localRotation = Quaternion.Slerp(inicio, destino, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        objeto.localRotation = destino;
    }

    private static void Sonar(AudioSource fuente, AudioClip clip, bool repetir = false)
    {
        if (clip == null || fuente == null) return;
        fuente.clip = clip;
        fuente.loop = repetir;
        fuente.Play();
    }

    private void Mostrar(string texto, float segundos)
    {
        mensaje = texto;
        hastaMensaje = Time.time + segundos;
    }

    private void OnGUI()
    {
        float escala = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        var estilo = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            fontSize = Mathf.Max(14, Mathf.RoundToInt(23 * escala))
        };
        estilo.normal.textColor = Color.white;
        if (fundido > 0f)
        {
            Color previo = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fundido);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previo;
            if (mostrarFin)
            {
                var titulo = new GUIStyle(estilo) { fontSize = Mathf.RoundToInt(54 * escala), fontStyle = FontStyle.Bold };
                titulo.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
                GUI.Label(new Rect(0, Screen.height * 0.42f, Screen.width, 80 * escala), "Fin del turno", titulo);
                return;
            }
        }
        if (fase == Fase.Apagon)
        {
            estilo.fontSize = Mathf.RoundToInt(68 * escala);
            estilo.fontStyle = FontStyle.Bold;
            estilo.normal.textColor = new Color(1f, 0.18f, 0.2f);
            GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 100 * escala), "CORRE", estilo);
            return;
        }
        if (!string.IsNullOrEmpty(accion))
            GUI.Label(new Rect(0, Screen.height * 0.54f, Screen.width, 35 * escala), accion, estilo);
        if (mensaje == null || Time.time >= hastaMensaje) return;
        var area = new Rect(Screen.width * 0.12f, Screen.height * 0.72f, Screen.width * 0.76f, Screen.height * 0.24f);
        Color color = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.78f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(new Rect(area.x + 14, area.y, area.width - 28, area.height), mensaje, estilo);
    }
}
