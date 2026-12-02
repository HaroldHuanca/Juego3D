using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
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
    [SerializeField, Min(0)] private float esperaTrasAbrir = 30f;
    [SerializeField, Min(1)] private float radioInicial = 10f;
    [SerializeField, Min(0.1f)] private float intervaloPatrulla = 10f;
    [SerializeField, Min(0.1f)] private float velocidadPatrulla = 1.75f;
    [SerializeField, Min(1)] private float radioDeteccionInicial = 7f;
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
    private NavMeshTriangulation mapaPatrulla;
    [SerializeField] private Transform salida1;
    [SerializeField] private Transform salida2;
    [SerializeField] private Transform servidores;

    private sealed class Monstruo
    {
        public NavMeshAgent agente;
        public MonstruoWarehouse susto;
        public Animator animador;
        public float radioFijo;
        public float siguienteDestino;
        public Vector3? destinoPatrulla;
        public bool reanudarRuta;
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
            if (monstruo.susto.EnCaptura || !agente.isOnNavMesh)
                continue;

            int escalones = monstruo.radioFijo > 0f ? Mathf.FloorToInt((Time.time - inicioAcecho) / 30f) : 0;
            float radioDeteccion = monstruo.radioFijo > 0f ? monstruo.radioFijo + escalones * 10f :
                radioDeteccionInicial + 0.5f * Mathf.Floor((Time.time - inicioAcecho) / 10f);
            float distancia = Vector3.Distance(jugador.transform.position, agente.transform.position);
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

            ActualizarMovimiento(monstruo, listo && visible && distancia <= radioDeteccion, escalones * 4f);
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
        if (referencia != null && NavMesh.SamplePosition(referencia.position, out var punto, 8f, NavMesh.AllAreas))
            aparicion = punto.position;
        else
            Debug.LogWarning($"No se encontró una posición navegable cerca de {nombre}. Se usa una aparición alternativa.", this);

        if (!CrearMonstruo(aparicion, radio))
            Debug.LogError($"No se pudo colocar el monstruo de {nombre}.", this);
    }

    private bool PrepararNavegacion(out Vector3 aparicion, bool exigirAparicion = true)
    {
        if (!PrepararNavegacion(NavMeshCollectGeometry.PhysicsColliders, exigirAparicion, out aparicion) &&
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
        monstruos.Add(new Monstruo { agente = agente, susto = susto, animador = animador, radioFijo = radio });
        return true;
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
        if (!NavMesh.SamplePosition(PiesJugador(), out var desde, 2.5f, NavMesh.AllAreas))
            return false;

        Vector3 origen = desde.position;
        for (int intento = 0; intento < 48; intento++)
        {
            Vector2 direccion = Random.insideUnitCircle.normalized;
            float distancia = Random.Range(intento < 24 ? 5f : 2.8f, radioInicial);
            Vector3 propuesta = origen + new Vector3(direccion.x, 0, direccion.y) * distancia;
            if (NavMesh.SamplePosition(propuesta, out var candidato, 1.5f, NavMesh.AllAreas) &&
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
            monstruo.agente.ResetPath();
            monstruo.siguienteRutaPersecucion = 0f;
            monstruo.reanudarRuta = !monstruo.persiguiendo;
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
        if (NavMesh.SamplePosition(PiesJugador(), out var destino, 1.5f, monstruo.agente.areaMask))
            TrazarRuta(monstruo.agente, destino.position);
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
        if (Time.time >= monstruo.siguienteDestino)
        {
            monstruo.siguienteDestino = Time.time + intervaloPatrulla;
            if (ElegirDestino(monstruo))
                monstruo.reanudarRuta = false;
        }

        if (!monstruo.reanudarRuta)
            return;

        monstruo.reanudarRuta = false;
        if (monstruo.destinoPatrulla.HasValue)
            TrazarRuta(monstruo.agente, monstruo.destinoPatrulla.Value);
    }

    private bool ElegirDestino(Monstruo monstruo)
    {
        Vector3 origen = monstruo.agente.transform.position;
        float radio = radioInicial + Mathf.Floor((Time.time - inicioAcecho) / 10f);
        for (int intento = 0; intento < 24; intento++)
        {
            Vector3 propuesta;
            if (monstruo.radioFijo > 0f)
            {
                int triangulo = Random.Range(0, mapaPatrulla.indices.Length / 3) * 3;
                propuesta = (mapaPatrulla.vertices[mapaPatrulla.indices[triangulo]] +
                    mapaPatrulla.vertices[mapaPatrulla.indices[triangulo + 1]] +
                    mapaPatrulla.vertices[mapaPatrulla.indices[triangulo + 2]]) / 3f;
            }
            else
            {
                Vector2 paso = Random.insideUnitCircle * radio;
                propuesta = origen + new Vector3(paso.x, 0f, paso.y);
            }
            if (!NavMesh.SamplePosition(propuesta, out var candidato, 1.5f, NavMesh.AllAreas))
                continue;

            Vector3 destino = candidato.position;
            if ((destino - origen).sqrMagnitude < 2.5f * 2.5f ||
                (monstruo.destinoPatrulla.HasValue && (destino - monstruo.destinoPatrulla.Value).sqrMagnitude < 1f) ||
                !TrazarRuta(monstruo.agente, destino))
                continue;

            monstruo.destinoPatrulla = destino;
            return true;
        }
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
        monstruo.reanudarRuta = true;

        Vector3 pies = PiesJugador();
        if (!NavMesh.SamplePosition(pies, out var salida, 2f, NavMesh.AllAreas))
            return;

        float radio = jugador.radius * Mathf.Max(Mathf.Abs(jugador.transform.lossyScale.x), Mathf.Abs(jugador.transform.lossyScale.z));
        float altura = jugador.bounds.size.y;
        int mascara = ~(1 << jugador.gameObject.layer);
        for (int intento = 0; intento < 48; intento++)
        {
            Vector2 direccion = Random.insideUnitCircle.normalized;
            float distancia = distanciaEmpuje + (intento / 16) * 0.7f;
            Vector3 propuesta = origen + new Vector3(direccion.x, 0, direccion.y) * distancia;
            if (!NavMesh.SamplePosition(propuesta, out var candidato, 0.9f, NavMesh.AllAreas))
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

    private static bool RutaCompleta(Vector3 origen, Vector3 destino)
    {
        var ruta = new NavMeshPath();
        return NavMesh.CalculatePath(origen, destino, NavMesh.AllAreas, ruta) &&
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
            if (instanciaNavegacion.valid)
            {
                if (exigirAparicion)
                {
                    if (BuscarAparicion(out aparicion))
                        return true;
                }
                else
                {
                    mapaPatrulla = NavMesh.CalculateTriangulation();
                    if (mapaPatrulla.indices.Length >= 3)
                    {
                        if (NavMesh.SamplePosition(PiesJugador(), out var cerca, 4f, NavMesh.AllAreas))
                            aparicion = cerca.position;
                        else
                        {
                            int[] indices = mapaPatrulla.indices;
                            Vector3[] vertices = mapaPatrulla.vertices;
                            aparicion = (vertices[indices[0]] + vertices[indices[1]] + vertices[indices[2]]) / 3f;
                        }

                        return true;
                    }
                }
            }
        }

        LiberarNavegacion();
        return false;
    }

    private void LiberarNavegacion()
    {
        if (instanciaNavegacion.valid)
            instanciaNavegacion.Remove();

        if (datosNavegacion != null)
            Destroy(datosNavegacion);
        datosNavegacion = null;
        mapaPatrulla = default;
    }

    private void OnDisable() => AplicarEfectoCamara(0f);

    private void OnDestroy() => LiberarNavegacion();
}
