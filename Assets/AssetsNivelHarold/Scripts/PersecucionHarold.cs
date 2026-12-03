using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Random = UnityEngine.Random;

public class PersecucionHarold : MonoBehaviour
{
    [SerializeField] private ControladorAccesoHarold acceso;
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private GuionNivelHarold guion;
    [SerializeField] private VidaJugador vida;
    [SerializeField] private GameObject modeloMonstruo;
    [SerializeField] private RuntimeAnimatorController animacion;
    [SerializeField] private Material material;
    [SerializeField] private AudioClip sonidoSusto;
    [SerializeField] private AudioClip sonidoCaminar;
    [SerializeField] private AudioClip sonidoGemidos;
    private const float DistanciaMinimaAudio = 15f;
    private const float DistanciaMaximaAudio = 20f;
    private const float PausaEntreGemidos = 10f;
    private const double DuracionGemido = 5d;
    [SerializeField, Min(0)] private float esperaTrasAbrir = 30f;
    [SerializeField, Min(1)] private float radioInicial = 10f;
    [SerializeField, Min(0.1f)] private float intervaloPatrulla = 10f;
    [SerializeField, Min(0.1f)] private float velocidadPatrulla = 1.75f;
    [SerializeField, Min(1)] private float radioDeteccionInicial = 10f;
    [SerializeField, Min(0.1f)] private float velocidadPersecucion = 2.3f;
    [SerializeField, Range(0f, 0.24f)] private float intensidadCamara = 0.23f;
    [SerializeField, Min(0)] private float danio = 25f;
    [SerializeField, Min(0.1f)] private float recarga = 4f;
    [SerializeField, Min(1)] private float distanciaEmpuje = 5f;

    private CharacterController jugador;
    private EsconditeHarold escondite;
    private Camara camara;
    private NavMeshData datosNavegacion;
    private NavMeshDataInstance instanciaNavegacion;
    [SerializeField, Tooltip("Superficie activa con NavMesh horneado para reemplazar la generación automática.")]
    private NavMeshSurface superficieNavegacion;
    [SerializeField] private Transform salida1;
    [SerializeField] private Transform salida2;
    [SerializeField] private Transform servidores;

    private sealed class Monstruo
    {
        public NavMeshAgent agente;
        public MonstruoWarehouse susto;
        public Animator animador;
        public AudioSource pasos;
        public AudioSource gemidos;
        public double siguienteGemido;
        public float radioFijo;
        public float siguienteDestino;
        public Vector3? destinoPatrulla;
        public float reintentarPatrulla;
        public float siguienteRevisionPatrulla;
        public Vector3 posicionRevisionPatrulla;
        public bool persiguiendo;
        public float siguienteRutaPersecucion;
    }

    private readonly List<Monstruo> monstruos = new();
    private float inicioCuenta = -1f;
    private float inicioAcecho;
    private float siguienteAtaque;
    private bool iniciado;
    private bool segundoAcechoIniciado;

    public bool JugadorCapturado => monstruos.Exists(monstruo => monstruo.susto.EnCaptura);

    public bool AlAcecho => monstruos.Count > 0 && !energia.EnergiaRestablecida &&
        !JugadorCapturado;

    private void Start()
    {
        if (acceso == null || energia == null || guion == null ||
            vida == null || modeloMonstruo == null || animacion == null ||
            !vida.TryGetComponent(out jugador))
        {
            Debug.LogError("Faltan referencias en PersecucionHarold.", this);
            enabled = false;
            return;
        }

        if (sonidoCaminar == null)
            sonidoCaminar = Resources.Load<AudioClip>("AudioHarold/caminarMonstruo");
        if (sonidoGemidos == null)
            sonidoGemidos = Resources.Load<AudioClip>("AudioHarold/gemidosMonstruo");

        escondite = jugador.GetComponent<EsconditeHarold>();
        camara = jugador.GetComponentInChildren<Camara>();
    }

    private void Update()
    {
        if (!iniciado && acceso.AperturaCompleta)
        {
            if (inicioCuenta < 0f)
            {
                inicioCuenta = Time.time;
                Debug.Log($"Corredizas abiertas. Segundo apagón en {esperaTrasAbrir:g} segundos.", this);
            }

            if (Time.time - inicioCuenta >= esperaTrasAbrir)
                IniciarAcecho();
        }

        if (energia.SegundoAcechoActivo && !segundoAcechoIniciado)
            IniciarSegundoAcecho();

        if (monstruos.Count == 0)
            return;

        if (energia.EnergiaRestablecida)
        {
            RetirarMonstruos();
            return;
        }

        bool captura = JugadorCapturado;
        bool visible = escondite == null || !escondite.Oculto;
        bool listo = !captura && Time.time >= siguienteAtaque && vida.VidaActual > 0f;
        float intensidad = 0f;
        foreach (Monstruo monstruo in monstruos)
        {
            NavMeshAgent agente = monstruo.agente;
            float distancia = Vector3.Distance(jugador.transform.position, agente.transform.position);
            ActualizarSonidos(monstruo, distancia, captura);
            if (monstruo.susto.EnCaptura || !agente.isOnNavMesh)
                continue;

            bool segundoAcecho = monstruo.radioFijo > 0f;
            int escalones = Mathf.FloorToInt((Time.time - inicioAcecho) / (segundoAcecho ? 30f : 10f));
            float radioDeteccion = (segundoAcecho ? monstruo.radioFijo : radioDeteccionInicial) +
                escalones * (segundoAcecho ? 10f : 5f);
            float aumentoVelocidad = escalones * (segundoAcecho ? 4f : 2f);
            float cercania = 1f - Mathf.InverseLerp(1.8f, radioDeteccion, distancia);
            intensidad = Mathf.Max(intensidad, Mathf.SmoothStep(0f, 1f, cercania) * intensidadCamara);
            if (listo && visible && distancia <= 1.8f && AlcanceSinObstaculos(agente))
            {
                Vector3 origenAtaque = agente.transform.position;
                monstruo.susto.AtacarHarold(() => AplicarAtaque(monstruo, origenAtaque));
                captura = true;
                listo = false;
                continue;
            }

            ActualizarMovimiento(monstruo, listo && visible && distancia <= radioDeteccion, aumentoVelocidad);
            monstruo.animador.speed = agente.velocity.magnitude / 1.5f * 0.65f;
        }

        AplicarEfectoCamara(captura ? 0f : intensidad);
    }

    private void IniciarAcecho()
    {
        iniciado = true;
        if (!PrepararNavegacion(out Vector3 aparicion))
            return;

        if (!CrearMonstruo(aparicion, 0f) || !energia.IniciarSegundoApagon())
        {
            Debug.LogError("No se pudo colocar el monstruo o activar el segundo apagón.", this);
            RetirarMonstruos();
            return;
        }

        guion.ReproducirDialogo(GuionNivelHarold.Momento.PrimerAcecho);
    }

    private void IniciarSegundoAcecho()
    {
        segundoAcechoIniciado = true;
        RetirarMonstruos();
        if (!PrepararNavegacion(out Vector3 alternativa, exigirAparicion: false))
            return;

        CrearMonstruoCerca(salida1, "Salida1", acceso.PrimeraCorrediza, alternativa, 10f);
        CrearMonstruoCerca(salida2, "Salida2", acceso.SegundaCorrediza, alternativa, 20f);
        CrearMonstruoCerca(servidores, "server", null, alternativa, 30f);
    }

    private void CrearMonstruoCerca(Transform asignado, string nombre, Transform respaldo,
        Vector3 alternativa, float radio)
    {
        Transform referencia = asignado;
        if (referencia == null)
        {
            foreach (GameObject raiz in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform objeto in raiz.GetComponentsInChildren<Transform>())
                {
                    if (!string.Equals(objeto.name, nombre, StringComparison.OrdinalIgnoreCase))
                        continue;
                    referencia = objeto;
                    break;
                }

                if (referencia != null)
                    break;
            }
        }

        if (referencia == null)
            referencia = respaldo;

        Vector3 aparicion = alternativa;
        if (referencia != null && NavMesh.SamplePosition(referencia.position, out var punto, 8f, FiltroNavegacion))
            aparicion = punto.position;
        else
            Debug.LogWarning($"No se encontró una posición navegable cerca de {nombre}. Se usa una aparición alternativa.", this);

        if (!CrearMonstruo(aparicion, radio))
            Debug.LogError($"No se pudo colocar el monstruo de {nombre}.", this);
    }

    private bool PrepararNavegacion(out Vector3 aparicion, bool exigirAparicion = true)
    {
        if (superficieNavegacion != null)
        {
            if (!superficieNavegacion.isActiveAndEnabled || superficieNavegacion.navMeshData == null ||
                !BuscarAparicionInicial(exigirAparicion, out aparicion))
            {
                aparicion = default;
                Debug.LogError("El NavMesh del Inspector debe estar activo, horneado y cubrir la zona de juego.", this);
                return false;
            }
        }
        else if (!PrepararNavegacion(NavMeshCollectGeometry.PhysicsColliders, exigirAparicion, out aparicion) &&
            !PrepararNavegacion(NavMeshCollectGeometry.RenderMeshes, exigirAparicion, out aparicion))
        {
            Debug.LogError("NIvelHarold no tiene una ruta navegable para iniciar el acecho.", this);
            return false;
        }

        inicioAcecho = Time.time;
        siguienteAtaque = Time.time + 1.5f;
        return true;
    }

    private bool CrearMonstruo(Vector3 aparicion, float radio)
    {
        var actor = new GameObject(radio > 0f ? $"Monstruo de NIvelHarold ({radio:g} m)" : "Monstruo de NIvelHarold");
        actor.transform.SetParent(transform, false);
        actor.transform.position = aparicion;
        var modelo = Instantiate(modeloMonstruo, actor.transform, false);
        modelo.transform.localPosition = Vector3.zero;
        modelo.transform.localRotation = Quaternion.identity;
        Animator animador = PrepararModelo(modelo, actor.transform.position);

        NavMeshAgent agente = actor.AddComponent<NavMeshAgent>();
        if (superficieNavegacion != null)
            agente.agentTypeID = superficieNavegacion.agentTypeID;
        agente.radius = 0.45f;
        agente.height = 2f;
        agente.stoppingDistance = 0.9f;
        agente.acceleration = 7f;
        agente.angularSpeed = 180f;
        agente.speed = velocidadPatrulla;

        if (!agente.Warp(aparicion))
        {
            Destroy(actor);
            return false;
        }

        var susto = actor.AddComponent<MonstruoWarehouse>();
        susto.ConfigurarSustoHarold(jugador.transform, animador, sonidoSusto);
        monstruos.Add(new Monstruo
        {
            agente = agente,
            susto = susto,
            animador = animador,
            radioFijo = radio,
            pasos = CrearFuenteSonido(actor.transform, "Pasos", sonidoCaminar, 0.45f, continuo: true),
            gemidos = CrearFuenteSonido(actor.transform, "Gemidos", sonidoGemidos, 0.7f, continuo: false)
        });
        return true;
    }

    private static AudioSource CrearFuenteSonido(Transform actor, string nombre, AudioClip clip, float volumen, bool continuo)
    {
        if (clip == null)
            return null;

        var objeto = new GameObject(nombre);
        objeto.transform.SetParent(actor, false);
        AudioSource fuente = objeto.AddComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.clip = clip;
        fuente.spatialBlend = 1f;
        fuente.loop = continuo;
        fuente.volume = volumen;
        fuente.dopplerLevel = 0f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.minDistance = DistanciaMinimaAudio;
        fuente.maxDistance = DistanciaMaximaAudio;
        return fuente;
    }

    private static void ActualizarSonidos(Monstruo monstruo, float distancia, bool captura)
    {
        bool cerca = distancia < DistanciaMaximaAudio;
        if (monstruo.pasos != null)
        {
            bool caminando = cerca && !captura && monstruo.agente.isOnNavMesh &&
                monstruo.agente.velocity.sqrMagnitude > 0.04f;
            if (caminando && !monstruo.pasos.isPlaying)
                monstruo.pasos.Play();
            else if (!caminando && monstruo.pasos.isPlaying)
                monstruo.pasos.Stop();
        }

        if (monstruo.gemidos == null || !cerca || captura || AudioSettings.dspTime < monstruo.siguienteGemido)
            return;

        double inicio = AudioSettings.dspTime + 0.05d;
        double fin = inicio + Math.Min(DuracionGemido, monstruo.gemidos.clip.length);
        monstruo.gemidos.PlayScheduled(inicio);
        monstruo.gemidos.SetScheduledEndTime(fin);
        monstruo.siguienteGemido = fin + PausaEntreGemidos;
    }

    private Animator PrepararModelo(GameObject modelo, Vector3 origen)
    {
        Renderer[] superficies = modelo.GetComponentsInChildren<Renderer>();
        if (superficies.Length > 0)
        {
            Bounds medidas = superficies[0].bounds;
            foreach (Renderer parte in superficies)
            {
                medidas.Encapsulate(parte.bounds);
                if (material != null)
                {
                    Material[] materiales = parte.sharedMaterials;
                    Array.Fill(materiales, material);
                    parte.sharedMaterials = materiales;
                }
            }

            float escala = 2.15f / Mathf.Max(0.01f, medidas.size.y);
            modelo.transform.localScale *= escala;
            Vector3 baseModelo = new(medidas.center.x, medidas.min.y, medidas.center.z);
            modelo.transform.localPosition = (origen - baseModelo) * escala;
        }

        if (!modelo.TryGetComponent(out Animator animador) || animador == null)
            animador = modelo.AddComponent<Animator>();
        animador.runtimeAnimatorController = animacion;
        animador.applyRootMotion = false;
        animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return animador;
    }

    private bool BuscarAparicion(out Vector3 aparicion)
    {
        aparicion = default;
        if (!NavMesh.SamplePosition(PiesJugador(), out var desde, 2.5f, FiltroNavegacion))
            return false;

        Vector3 origen = desde.position;
        for (int intento = 0; intento < 48; intento++)
        {
            Vector2 direccion = Random.insideUnitCircle.normalized;
            float distancia = Random.Range(intento < 24 ? 5f : 2.8f, radioInicial);
            Vector3 propuesta = origen + new Vector3(direccion.x, 0, direccion.y) * distancia;
            if (NavMesh.SamplePosition(propuesta, out var candidato, 1.5f, FiltroNavegacion) &&
                Vector3.Distance(origen, candidato.position) >= 2.6f &&
                RutaCompleta(origen, candidato.position))
            {
                aparicion = candidato.position;
                return true;
            }
        }

        return false;
    }

    private void ActualizarMovimiento(Monstruo monstruo, bool detectado, float aumentoVelocidad)
    {
        if (detectado != monstruo.persiguiendo)
        {
            monstruo.persiguiendo = detectado;
            monstruo.siguienteRutaPersecucion = 0f;
            monstruo.siguienteDestino = 0f;
            monstruo.reintentarPatrulla = 0f;
            monstruo.siguienteRevisionPatrulla = 0f;
        }

        monstruo.agente.speed = (detectado ? velocidadPersecucion : velocidadPatrulla) + aumentoVelocidad;
        if (!monstruo.persiguiendo)
        {
            ActualizarPatrulla(monstruo);
            return;
        }

        if (Time.time < monstruo.siguienteRutaPersecucion)
            return;

        monstruo.siguienteRutaPersecucion = Time.time + 0.35f;
        if (NavMesh.SamplePosition(PiesJugador(), out var destino, 1.5f, FiltroNavegacion) &&
            TrazarRuta(monstruo.agente, destino.position))
            return;

        // Una isla desconectada no debe dejar al monstruo inmóvil.
        ActualizarPatrulla(monstruo);
    }

    private void AplicarEfectoCamara(float intensidad)
    {
        if (RetroCameraOverlay.Instance != null &&
            RetroCameraOverlay.Instance.gameObject.scene == gameObject.scene)
            RetroCameraOverlay.Instance.EstablecerInterferenciaPersecucion(intensidad);

        if (camara != null)
            camara.EstablecerTemblorPersecucion(intensidad * 0.6f);
    }

    private void ActualizarPatrulla(Monstruo monstruo)
    {
        NavMeshAgent agente = monstruo.agente;
        if (agente.pathPending || Time.time < monstruo.reintentarPatrulla)
            return;

        bool sinRuta = !agente.hasPath || agente.pathStatus != NavMeshPathStatus.PathComplete ||
            agente.remainingDistance <= agente.stoppingDistance + 0.1f;
        bool atascado = false;
        if (Time.time >= monstruo.siguienteRevisionPatrulla)
        {
            Vector3 posicion = agente.transform.position;
            atascado = monstruo.siguienteRevisionPatrulla > 0f &&
                (posicion - monstruo.posicionRevisionPatrulla).sqrMagnitude < 0.04f;
            monstruo.posicionRevisionPatrulla = posicion;
            monstruo.siguienteRevisionPatrulla = Time.time + 1f;
        }

        if (!sinRuta && !atascado && Time.time < monstruo.siguienteDestino)
            return;

        bool encontro = ElegirDestino(monstruo);
        // Reintentar pronto incluso si este lote de candidatos falla.
        monstruo.siguienteDestino = Time.time + (encontro ? intervaloPatrulla : 0.5f);
        monstruo.reintentarPatrulla = encontro ? 0f : monstruo.siguienteDestino;
    }

    private bool ElegirDestino(Monstruo monstruo)
    {
        NavMeshAgent agente = monstruo.agente;
        Vector3 origen = agente.transform.position;
        float radio = Mathf.Max(4f, radioInicial);
        float distanciaMinima = Mathf.Max(1.25f, agente.stoppingDistance + 0.5f);
        float anguloInicial = Random.Range(0f, 2f * Mathf.PI);
        for (int intento = 0; intento < 16; intento++)
        {
            float angulo = anguloInicial + intento * Mathf.PI / 4f;
            float distancia = intento < 8 ? radio * Random.Range(0.55f, 1f) : distanciaMinima * 1.5f;
            Vector3 propuesta = origen + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * distancia;
            if (!NavMesh.SamplePosition(propuesta, out var candidato, 1.75f, FiltroNavegacion))
                continue;

            Vector3 destino = candidato.position;
            if ((destino - origen).sqrMagnitude < distanciaMinima * distanciaMinima ||
                (monstruo.destinoPatrulla.HasValue && (destino - monstruo.destinoPatrulla.Value).sqrMagnitude < 1f) ||
                !TrazarRuta(agente, destino))
                continue;

            monstruo.destinoPatrulla = destino;
            return true;
        }

        // Tras intentar alternativas, el destino anterior puede servir desde una nueva posición.
        monstruo.destinoPatrulla = null;
        return false;
    }

    private static bool TrazarRuta(NavMeshAgent agente, Vector3 destino)
    {
        var ruta = new NavMeshPath();
        return agente.CalculatePath(destino, ruta) &&
            ruta.status == NavMeshPathStatus.PathComplete && agente.SetPath(ruta);
    }

    private Vector3 PiesJugador() => new(jugador.bounds.center.x, jugador.bounds.min.y, jugador.bounds.center.z);

    private bool AlcanceSinObstaculos(NavMeshAgent agente)
    {
        Vector3 origen = agente.transform.position + Vector3.up * 1.15f;
        Vector3 destino = jugador.bounds.center;
        return !Physics.Linecast(origen, destino, ~(1 << jugador.gameObject.layer), QueryTriggerInteraction.Ignore);
    }

    private void AplicarAtaque(Monstruo monstruo, Vector3 origen)
    {
        vida.RecibirDanio(danio);
        if (vida.VidaActual <= 0f)
            return;

        siguienteAtaque = Time.time + recarga;
        monstruo.siguienteDestino = 0f;

        Vector3 pies = PiesJugador();
        if (!NavMesh.SamplePosition(pies, out var salida, 2f, FiltroNavegacion))
            return;

        float radio = jugador.radius * Mathf.Max(Mathf.Abs(jugador.transform.lossyScale.x), Mathf.Abs(jugador.transform.lossyScale.z));
        float altura = jugador.bounds.size.y;
        int mascara = ~(1 << jugador.gameObject.layer);
        for (int intento = 0; intento < 48; intento++)
        {
            Vector2 direccion = Random.insideUnitCircle.normalized;
            float distancia = distanciaEmpuje + (intento / 16) * 0.7f;
            Vector3 propuesta = origen + new Vector3(direccion.x, 0, direccion.y) * distancia;
            if (!NavMesh.SamplePosition(propuesta, out var candidato, 0.9f, FiltroNavegacion))
                continue;

            Vector3 separacion = candidato.position - origen;
            separacion.y = 0f;
            if (separacion.magnitude < distanciaEmpuje - 0.15f ||
                Mathf.Abs(candidato.position.y - pies.y) > 0.6f ||
                !RutaCompleta(salida.position, candidato.position))
                continue;

            Vector3 inferior = candidato.position + Vector3.up * (radio + 0.06f);
            Vector3 superior = candidato.position + Vector3.up * (altura - radio + 0.06f);
            if (Physics.CheckCapsule(inferior, superior, radio, mascara, QueryTriggerInteraction.Ignore))
                continue;

            jugador.enabled = false;
            jugador.transform.position += candidato.position - pies + Vector3.up * 0.06f;
            jugador.enabled = true;
            return;
        }
    }

    private bool RutaCompleta(Vector3 origen, Vector3 destino)
    {
        var ruta = new NavMeshPath();
        return NavMesh.CalculatePath(origen, destino, FiltroNavegacion, ruta) &&
            ruta.status == NavMeshPathStatus.PathComplete;
    }

    public void DetenerAcecho()
    {
        enabled = false;
        RetirarMonstruos();
    }

    public void ReiniciarEspera()
    {
        iniciado = false;
        inicioCuenta = -1f;
        segundoAcechoIniciado = false;
        enabled = true;
    }

    private void RetirarMonstruos()
    {
        AplicarEfectoCamara(0f);
        foreach (Monstruo monstruo in monstruos)
        {
            if (monstruo.agente != null)
                Destroy(monstruo.agente.gameObject);
        }

        monstruos.Clear();
        LiberarNavegacion();
    }

    private bool PrepararNavegacion(NavMeshCollectGeometry geometria, bool exigirAparicion, out Vector3 aparicion)
    {
        aparicion = default;
        var fuentes = new List<NavMeshBuildSource>();
        var fuentesRaiz = new List<NavMeshBuildSource>();
        var marcas = new List<NavMeshBuildMarkup>();
        int capas = ~(1 << jugador.gameObject.layer);
        int noTransitable = NavMesh.GetAreaFromName("Not Walkable");
        Bounds limites = default;

        foreach (GameObject raiz in gameObject.scene.GetRootGameObjects())
        {
            fuentesRaiz.Clear();
            NavMeshBuilder.CollectSources(raiz.transform, capas, geometria, 0, marcas, fuentesRaiz);
            foreach (NavMeshBuildSource original in fuentesRaiz)
            {
                NavMeshBuildSource fuente = original;
                if (fuente.sourceObject is Mesh malla && !malla.isReadable)
                {
                    // Los colliders importados pueden cocinarse sin acceso de lectura.
                    // Su volumen sigue bloqueando al agente. Los adornos sin collider se omiten.
                    if (geometria != NavMeshCollectGeometry.PhysicsColliders || fuente.component is not Collider)
                        continue;

                    Bounds volumen = malla.bounds;
                    fuente.shape = NavMeshBuildSourceShape.Box;
                    fuente.transform *= Matrix4x4.Translate(volumen.center);
                    fuente.size = Vector3.Max(volumen.size, Vector3.one * 0.02f);
                    fuente.area = noTransitable;
                    fuente.sourceObject = null;
                }

                Bounds extension;
                if (fuente.component is Collider colision)
                {
                    if (colision.isTrigger)
                        continue;
                    extension = colision.bounds;
                }
                else if (fuente.component is Renderer renderer)
                    extension = renderer.bounds;
                else
                    continue;

                if (fuentes.Count == 0) limites = extension;
                else limites.Encapsulate(extension);
                fuentes.Add(fuente);
            }
        }

        if (fuentes.Count == 0)
            return false;

        limites.Expand(0.2f);
        datosNavegacion = NavMeshBuilder.BuildNavMeshData(
            NavMesh.GetSettingsByID(0), fuentes, limites, Vector3.zero, Quaternion.identity);
        if (datosNavegacion != null)
        {
            instanciaNavegacion = NavMesh.AddNavMeshData(datosNavegacion);
            if (instanciaNavegacion.valid && BuscarAparicionInicial(exigirAparicion, out aparicion))
                return true;
        }

        LiberarNavegacion();
        return false;
    }

    private NavMeshQueryFilter FiltroNavegacion => new()
    {
        agentTypeID = superficieNavegacion != null ? superficieNavegacion.agentTypeID : NavMesh.GetSettingsByID(0).agentTypeID,
        areaMask = NavMesh.AllAreas
    };

    private bool BuscarAparicionInicial(bool buscarLejos, out Vector3 aparicion)
    {
        if (buscarLejos)
            return BuscarAparicion(out aparicion);

        bool cerca = NavMesh.SamplePosition(PiesJugador(), out var punto, 4f, FiltroNavegacion);
        aparicion = punto.position;
        return cerca;
    }

    private void LiberarNavegacion()
    {
        if (instanciaNavegacion.valid)
            instanciaNavegacion.Remove();

        if (datosNavegacion != null)
            Destroy(datosNavegacion);
        datosNavegacion = null;
    }

    private void OnDisable() => AplicarEfectoCamara(0f);

    private void OnDestroy() => LiberarNavegacion();
}
