using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class ControladorBrilloHarold : MonoBehaviour
{
    [SerializeField] private Camera jugador;
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private ControladorAccesoHarold acceso;
    [SerializeField] private Shader shaderResaltado;
    [Tooltip("Distancia máxima a la superficie del objeto. Cero desactiva el resaltado.")]
    [SerializeField, Min(0f)] private float radioActivacion = 5f;

    private const string RecursoShader = "ResaltadoHarold";

    private Transform vistaJugador;
    private Transform cuerpoJugador;
    private readonly List<Objetivo> objetivos = new();
    private Material materialResaltado;
    private Material materialRojo;

    private class Objetivo
    {
        public Transform raiz;
        public Func<bool> disponible;
        public Func<Vector3, float, bool> proximidad;
        public MeshRenderer[] superficies;
        public Material material;
        public MeshRenderer[] siluetas;
    }

    private void Start()
    {
        vistaJugador = ResolverVistaJugador();
        if (shaderResaltado == null)
            shaderResaltado = Resources.Load<Shader>(RecursoShader);

        if (vistaJugador == null)
        {
            Debug.LogError("El resaltado de NIvelHarold no encontró la cámara ni el jugador.", this);
            enabled = false;
            return;
        }

        if (shaderResaltado == null || !shaderResaltado.isSupported)
        {
            Debug.LogError("El resaltado de NIvelHarold no pudo cargar un shader compatible.", this);
            enabled = false;
            return;
        }

        materialResaltado = new Material(shaderResaltado) { hideFlags = HideFlags.DontSave };
        materialRojo = new Material(materialResaltado);
        materialRojo.SetColor("_ColorResaltado", new Color(1.2f, 0.04f, 0.06f));
        foreach (ObjetoInteractuable objeto in FindObjectsByType<ObjetoInteractuable>(FindObjectsInactive.Include))
        {
            if (objeto.gameObject.scene == gameObject.scene)
                RegistrarRecogible(objeto);
        }

        if (energia != null && energia.PuntosEnergia != null)
        {
            foreach (Transform punto in energia.PuntosEnergia)
            {
                Registrar(punto, () => energia != null && energia.isActiveAndEnabled && energia.PuntoDisponible(punto));
                Registrar(punto, () => energia != null && energia.isActiveAndEnabled && energia.PuedeCortar(punto),
                    material: materialRojo);
            }
        }

        if (acceso != null)
            Registrar(acceso.Lector, () => acceso != null && acceso.isActiveAndEnabled && !acceso.Abiertas);

        JugadorRecolectorHarold recolector = vistaJugador.GetComponentInParent<JugadorRecolectorHarold>();
        cuerpoJugador = recolector != null ? recolector.transform : vistaJugador;
        foreach (CorreoLaptopHarold correo in CorreoLaptopHarold.BuscarEnEscena(gameObject.scene))
            Registrar(correo.transform, () => correo != null && correo.PuedeResaltar,
                (posicion, radio) => correo != null && correo.EstaCerca(posicion, radio));
    }

    private Transform ResolverVistaJugador()
    {
        if (jugador != null)
            return jugador.transform;

        Camera principal = Camera.main;
        if (principal != null && principal.gameObject.scene == gameObject.scene)
            return principal.transform;

        foreach (JugadorRecolectorHarold recolector in FindObjectsByType<JugadorRecolectorHarold>())
        {
            if (recolector.gameObject.scene == gameObject.scene)
                return recolector.transform;
        }
        return null;
    }

    public void RegistrarRecogible(ObjetoInteractuable objeto)
    {
        if (materialResaltado != null)
            Registrar(objeto.transform, () => objeto != null && objeto.Recolectable);
    }

    private void Registrar(Transform raiz, Func<bool> disponible, Func<Vector3, float, bool> proximidad = null, Material material = null)
    {
        if (raiz == null)
            return;

        MeshRenderer[] superficies = raiz.GetComponentsInChildren<MeshRenderer>(true);
        objetivos.Add(new Objetivo
        {
            raiz = raiz,
            disponible = disponible,
            proximidad = proximidad,
            material = material != null ? material : materialResaltado,
            superficies = superficies,
            siluetas = new MeshRenderer[superficies.Length]
        });
    }

    private void LateUpdate()
    {
        if (vistaJugador == null)
            return;

        Vector3 vista = vistaJugador.position;
        float radioCuadrado = radioActivacion * radioActivacion;
        foreach (Objetivo objetivo in objetivos)
        {
            bool disponible = radioActivacion > 0 && objetivo.raiz != null &&
                objetivo.raiz.gameObject.activeInHierarchy && objetivo.disponible();
            bool cerca = false;
            if (disponible && objetivo.proximidad != null)
            {
                cerca = objetivo.proximidad(cuerpoJugador.position, radioActivacion);
            }
            else if (disponible)
            {
                foreach (MeshRenderer superficie in objetivo.superficies)
                {
                    if (EsVisible(superficie) && superficie.bounds.SqrDistance(vista) <= radioCuadrado)
                    {
                        cerca = true;
                        break;
                    }
                }
            }

            for (int i = 0; i < objetivo.superficies.Length; i++)
            {
                MeshRenderer superficie = objetivo.superficies[i];
                bool mostrar = cerca && EsVisible(superficie);
                if (mostrar && objetivo.siluetas[i] == null)
                    objetivo.siluetas[i] = CrearSilueta(superficie, objetivo.material);

                if (objetivo.siluetas[i] != null)
                    objetivo.siluetas[i].enabled = mostrar;
            }
        }
    }

    private static bool EsVisible(MeshRenderer superficie) =>
        superficie != null && superficie.enabled && superficie.gameObject.activeInHierarchy;

    private MeshRenderer CrearSilueta(MeshRenderer superficie, Material material)
    {
        if (!superficie.TryGetComponent<MeshFilter>(out var filtro) || filtro.sharedMesh == null)
            return null;

        Mesh malla = filtro.sharedMesh;
        var objeto = new GameObject("Silueta de interacción", typeof(MeshFilter), typeof(MeshRenderer));
        objeto.hideFlags = HideFlags.DontSave;
        // La geometría del resaltado se dibuja en la capa Default.
        // La capa de interacción del modelo sigue reservada para sus colliders.
        objeto.layer = 0;
        objeto.transform.SetParent(superficie.transform, false);
        objeto.GetComponent<MeshFilter>().sharedMesh = malla;

        var materiales = new Material[malla.subMeshCount];
        Array.Fill(materiales, material);
        MeshRenderer silueta = objeto.GetComponent<MeshRenderer>();
        silueta.sharedMaterials = materiales;
        silueta.shadowCastingMode = ShadowCastingMode.Off;
        silueta.receiveShadows = false;
        silueta.allowOcclusionWhenDynamic = false;
        silueta.lightProbeUsage = LightProbeUsage.Off;
        silueta.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return silueta;
    }

    private void OnDisable()
    {
        foreach (Objetivo objetivo in objetivos)
        {
            foreach (MeshRenderer silueta in objetivo.siluetas)
            {
                if (silueta != null)
                    silueta.enabled = false;
            }
        }
    }

    private void OnDestroy()
    {
        foreach (Objetivo objetivo in objetivos)
        {
            foreach (MeshRenderer silueta in objetivo.siluetas)
            {
                if (silueta != null)
                    Destroy(silueta.gameObject);
            }
        }

        if (materialResaltado != null)
            Destroy(materialResaltado);
        if (materialRojo != null) Destroy(materialRojo);
    }

    private void OnDrawGizmosSelected()
    {
        Transform vista = vistaJugador != null ? vistaJugador : ResolverVistaJugador();
        if (vista == null)
            return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(vista.position, radioActivacion);
    }
}
