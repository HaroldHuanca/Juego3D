using System;
using System.Collections;
using UnityEngine;

public class ControladorAccesoHarold : MonoBehaviour
{
    [SerializeField] private Transform lector;
    [SerializeField] private AudioClip sonidoExito;
    [SerializeField] private AudioClip sonidoError;
    [SerializeField] private Transform corrediza1;
    [SerializeField] private Transform corrediza2;
    [SerializeField] private DefinicionObjeto tarjetaAutorizada;
    [SerializeField] private DefinicionObjeto tarjetaMcLovin;
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private UIControladorNotificaciones notificaciones;
    [SerializeField, Min(0.1f)] private float duracionApertura = 1.2f;

    private Renderer[] superficiesLector = Array.Empty<Renderer>();
    private bool abiertas;
    private Hoja primera;
    private Hoja segunda;

    public event Action AntesDeAbrir;

    public Transform Lector => lector;
    public Transform PrimeraCorrediza => corrediza1;
    public Transform SegundaCorrediza => corrediza2;
    public bool Abiertas => abiertas;
    public bool AperturaCompleta { get; private set; }

    private readonly struct Hoja
    {
        public readonly Transform transform;
        public readonly Vector3 desplazamiento;
        public readonly Transform colision;
        public readonly Vector3 posicionCerrada;
        public readonly Vector3 colisionCerrada;

        public Hoja(Transform transform, Vector3 desplazamiento, Transform colision)
        {
            this.transform = transform;
            this.desplazamiento = desplazamiento;
            this.colision = colision;
            posicionCerrada = transform.position;
            colisionCerrada = colision != null ? colision.position : Vector3.zero;
        }
    }

    private void Awake()
    {
        if (sonidoExito == null)
            sonidoExito = Resources.Load<AudioClip>("AudioHarold/sonido_exito");
        if (sonidoError == null)
            sonidoError = Resources.Load<AudioClip>("AudioHarold/sonido_error");

        if (lector == null) lector = BuscarEnEscena("LectorTarjeta");
        if (corrediza1 == null) corrediza1 = BuscarEnEscena("corrediza1");
        if (corrediza2 == null) corrediza2 = BuscarEnEscena("corrediza2");

        if (lector != null)
            superficiesLector = lector.GetComponentsInChildren<Renderer>();

        PrepararHoja(corrediza1, out primera);
        PrepararHoja(corrediza2, out segunda);
    }

    private Transform BuscarEnEscena(string nombre)
    {
        foreach (GameObject raiz in gameObject.scene.GetRootGameObjects())
        {
            foreach (Transform parte in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(parte.name, nombre, StringComparison.OrdinalIgnoreCase))
                    return parte;
            }
        }
        return null;
    }

    public bool DetectarLector(Ray rayo, float alcance)
    {
        if (!isActiveAndEnabled || abiertas || lector == null || !lector.gameObject.activeInHierarchy)
            return false;

        float alcanceCuadrado = alcance * alcance;
        foreach (Renderer superficie in superficiesLector)
        {
            if (superficie == null || !superficie.enabled || !superficie.gameObject.activeInHierarchy)
                continue;

            Bounds limites = superficie.bounds;
            Vector3 haciaLector = limites.ClosestPoint(rayo.origin) - rayo.origin;
            if (haciaLector.sqrMagnitude <= alcanceCuadrado &&
                (haciaLector.sqrMagnitude <= 0.25f || Vector3.Dot(rayo.direction, haciaLector.normalized) >= 0.55f))
                return true;
        }

        return false;
    }

    public void UsarLector(EntradaInventario tarjeta)
    {
        if (abiertas)
            return;

        if (energia == null || !energia.isActiveAndEnabled || energia.gameObject.scene != gameObject.scene)
            energia = BuscarControladorEnergia();

        if (energia == null)
        {
            Debug.LogError("LectorTarjeta no encontró un controlador de energía activo en NIvelHarold.", this);
            ReproducirRespuesta(sonidoError);
            notificaciones?.Mostrar("Lector fuera de servicio");
            return;
        }

        if (!energia.EnergiaRestablecida)
        {
            ReproducirRespuesta(sonidoError);
            notificaciones?.Mostrar("Lector sin energía · Restablece la electricidad");
            return;
        }

        if (tarjeta?.definicion == null ||
            (tarjeta.definicion != tarjetaAutorizada && tarjeta.definicion != tarjetaMcLovin))
        {
            ReproducirRespuesta(sonidoError);
            notificaciones?.Mostrar("Equipa IdBoss o IdMcLovin para usar el lector");
            return;
        }

        if (tarjeta.definicion != tarjetaAutorizada)
        {
            ReproducirRespuesta(sonidoError);
            notificaciones?.Mostrar("No tienes privilegios para entrar en esta instalación", tarjeta.icono);
            return;
        }

        if (primera.transform == null || segunda.transform == null || primera.transform == segunda.transform)
        {
            ReproducirRespuesta(sonidoError);
            notificaciones?.Mostrar("El lector no está conectado a ambas puertas");
            return;
        }

        AntesDeAbrir?.Invoke();
        abiertas = true;
        ReproducirRespuesta(sonidoExito);
        notificaciones?.Mostrar("Acceso autorizado", tarjetaAutorizada.Icono);
        StartCoroutine(Abrir(primera, segunda));
    }

    private void ReproducirRespuesta(AudioClip clip)
    {
        if (clip != null && lector != null)
            AudioSource.PlayClipAtPoint(clip, lector.position);
    }

    private ControladorEnergiaHarold BuscarControladorEnergia()
    {
        foreach (ControladorEnergiaHarold controlador in FindObjectsByType<ControladorEnergiaHarold>())
        {
            if (controlador.isActiveAndEnabled && controlador.gameObject.scene == gameObject.scene)
                return controlador;
        }

        return null;
    }

    private bool PrepararHoja(Transform puerta, out Hoja resultado)
    {
        resultado = default;
        if (puerta == null)
            return false;

        foreach (MeshRenderer hoja in puerta.GetComponentsInChildren<MeshRenderer>())
        {
            if (!string.Equals(hoja.name, "Sliding door", StringComparison.OrdinalIgnoreCase))
                continue;

            // En este FBX la hoja abierta se superpone a la mitad fija del marco.
            Transform marco = hoja.transform.parent;
            Renderer marcoVisible = marco != null ? marco.GetComponent<Renderer>() : null;
            if (marcoVisible == null)
                return false;

            if (!marco.TryGetComponent<MeshFilter>(out var mallaMarco) || mallaMarco.sharedMesh == null)
                return false;

            Vector3 eje = EjeHorizontal(marco, mallaMarco.sharedMesh.bounds.size);
            Vector3 desplazamiento = 2f * Vector3.Project(marcoVisible.bounds.center - hoja.bounds.center, eje);
            if (desplazamiento.sqrMagnitude < 0.01f)
                return false;

            resultado = new Hoja(hoja.transform, desplazamiento, CrearColisionSiFalta(hoja));
            return true;
        }
        return false;
    }

    private static Vector3 EjeHorizontal(Transform marco, Vector3 tamano)
    {
        Vector3 eje = Vector3.zero;
        for (int i = 0; i < 3; i++)
        {
            Vector3 local = Vector3.zero;
            local[i] = tamano[i];
            Vector3 candidato = Vector3.ProjectOnPlane(marco.TransformVector(local), Vector3.up);
            if (candidato.sqrMagnitude > eje.sqrMagnitude)
                eje = candidato;
        }
        return eje;
    }

    private Transform CrearColisionSiFalta(MeshRenderer hoja)
    {
        foreach (Collider colision in hoja.GetComponentsInChildren<Collider>())
        {
            if (colision.enabled && !colision.isTrigger)
                return null;
        }

        // Las hojas importadas usan una escala reflejada. La colisión se mueve en espacio global.
        var objeto = new GameObject($"Colisión de {hoja.transform.parent.name}");
        objeto.transform.SetParent(transform, false);
        objeto.transform.position = hoja.bounds.center;
        objeto.AddComponent<BoxCollider>().size = hoja.bounds.size;
        return objeto.transform;
    }

    public void RestaurarPuertasCerradas()
    {
        StopAllCoroutines();
        MoverHoja(primera, 0f);
        MoverHoja(segunda, 0f);
        abiertas = false;
        AperturaCompleta = false;
    }

    private IEnumerator Abrir(Hoja primera, Hoja segunda)
    {
        float tiempo = 0f;
        while (tiempo < duracionApertura)
        {
            tiempo += Time.deltaTime;
            float avance = Mathf.SmoothStep(0f, 1f, tiempo / duracionApertura);
            MoverHoja(primera, avance);
            MoverHoja(segunda, avance);
            yield return null;
        }
        AperturaCompleta = true;
    }

    private static void MoverHoja(Hoja hoja, float avance)
    {
        Vector3 desplazamiento = hoja.desplazamiento * avance;
        if (hoja.transform != null)
            hoja.transform.position = hoja.posicionCerrada + desplazamiento;
        if (hoja.colision != null)
            hoja.colision.position = hoja.colisionCerrada + desplazamiento;
    }
}
