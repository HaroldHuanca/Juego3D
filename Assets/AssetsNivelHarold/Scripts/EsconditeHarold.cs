using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public class EsconditeHarold : MonoBehaviour
{
    [SerializeField] private PersecucionHarold persecucion;
    [SerializeField, Min(0.1f)] private float alcance = 1.6f;
    [SerializeField, Min(0.3f)] private float alturaOculto = 0.65f;
    [SerializeField, Min(0.1f)] private float radioOculto = 0.19f;

    private readonly List<Renderer[]> muebles = new();
    private MonstruoWarehouse[] monstruos = Array.Empty<MonstruoWarehouse>();
    private float siguienteBusqueda;
    private PlayerMovement movimiento;
    private CharacterController capsula;
    private Camara camara;
    private Vector3 salida;
    private float alturaOriginal;
    private float radioOriginal;
    private Vector3 centroOriginal;
    private float escalonOriginal;
    private float margenOriginal;

    public bool Oculto { get; private set; }

    private void Awake()
    {
        movimiento = GetComponent<PlayerMovement>();
        capsula = GetComponent<CharacterController>();
        camara = GetComponentInChildren<Camara>();
    }

    private void Start()
    {
        foreach (GameObject raiz in gameObject.scene.GetRootGameObjects())
        {
            foreach (Transform candidato in raiz.GetComponentsInChildren<Transform>(true))
            {
                string nombre = candidato.name;
                int sufijo = nombre.IndexOf(" (", StringComparison.Ordinal);
                if (sufijo >= 0 && nombre.EndsWith(")", StringComparison.Ordinal))
                    nombre = nombre[..sufijo];

                if (nombre.Equals("desk", StringComparison.OrdinalIgnoreCase) ||
                    nombre.Equals("mesa", StringComparison.OrdinalIgnoreCase))
                    muebles.Add(candidato.GetComponentsInChildren<Renderer>(true));
            }
        }
    }

    private bool HayPersecucion()
    {
        if (persecucion != null && persecucion.AlAcecho)
            return true;

        if (Time.time >= siguienteBusqueda)
        {
            monstruos = FindObjectsByType<MonstruoWarehouse>();
            siguienteBusqueda = Time.time + 0.25f;
        }

        foreach (MonstruoWarehouse monstruo in monstruos)
        {
            if (monstruo != null && monstruo.gameObject.scene == gameObject.scene && monstruo.PersigueA(transform))
                return true;
        }
        return false;
    }

    public bool BuscarLugar(out Vector3 lugar)
    {
        lugar = default;
        if (!isActiveAndEnabled || Oculto || !movimiento.isActiveAndEnabled || !movimiento.EnSuelo ||
            !HayPersecucion())
            return false;

        float distanciaMinima = alcance * alcance;
        float altura = Mathf.Min(alturaOculto, capsula.height);
        float radio = Mathf.Min(radioOculto, capsula.radius, altura * 0.5f);
        Vector3 centro = CentroAgachado(altura);
        bool encontrado = false;
        float suelo = transform.TransformPoint(capsula.center - Vector3.up * capsula.height * 0.5f).y;
        float alturaMundo = altura * Mathf.Abs(transform.lossyScale.y);

        foreach (Renderer[] partes in muebles)
        {
            if (!ObtenerLimites(partes, out Bounds limites))
                continue;

            if (limites.min.y > suelo + 0.4f || limites.max.y < suelo + alturaMundo ||
                limites.max.y > suelo + 1.7f)
                continue;

            // Probar el centro y el espacio a ambos lados para evitar patas y cajoneras.
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    Vector3 candidato = new Vector3(limites.center.x + x * limites.size.x * 0.22f,
                        transform.position.y, limites.center.z + z * limites.size.z * 0.22f);
                    float distancia = (candidato - transform.position).sqrMagnitude;
                    Vector3 sobreSuelo = new Vector3(candidato.x, suelo + 0.18f, candidato.z);
                    if (distancia >= distanciaMinima ||
                        !Physics.Raycast(sobreSuelo, Vector3.down, 0.35f, ~(1 << gameObject.layer),
                            QueryTriggerInteraction.Ignore) ||
                        !EspacioLibre(candidato, centro, altura, radio) ||
                        !TrayectoLibre(candidato, centro, altura, radio))
                        continue;

                    lugar = candidato;
                    distanciaMinima = distancia;
                    encontrado = true;
                }
            }
        }
        return encontrado;
    }

    private static bool ObtenerLimites(Renderer[] partes, out Bounds limites)
    {
        limites = default;
        bool valido = false;
        foreach (Renderer parte in partes)
        {
            if (parte == null || !parte.enabled || !parte.gameObject.activeInHierarchy)
                continue;
            if (valido) limites.Encapsulate(parte.bounds);
            else limites = parte.bounds;
            valido = true;
        }
        return valido;
    }

    public void Ocultarse(Vector3 lugar)
    {
        if (Oculto || !HayPersecucion() || !movimiento.isActiveAndEnabled)
            return;

        alturaOriginal = capsula.height;
        radioOriginal = capsula.radius;
        centroOriginal = capsula.center;
        escalonOriginal = capsula.stepOffset;
        margenOriginal = capsula.skinWidth;
        salida = transform.position;

        float altura = Mathf.Min(alturaOculto, alturaOriginal);
        float radio = Mathf.Min(radioOculto, radioOriginal, altura * 0.5f);
        Vector3 centro = CentroAgachado(altura);
        if (!EspacioLibre(lugar, centro, altura, radio) || !TrayectoLibre(lugar, centro, altura, radio))
            return;

        movimiento.enabled = false;
        capsula.stepOffset = 0f;
        capsula.skinWidth = Mathf.Min(margenOriginal, radio * 0.1f);
        capsula.radius = radio;
        capsula.height = altura;
        capsula.center = centro;
        capsula.Move(lugar - transform.position);
        if ((transform.position - lugar).sqrMagnitude > 0.01f)
        {
            RestaurarPostura(salida);
            return;
        }

        Oculto = true;
        if (camara != null)
            camara.EstablecerAlturaEscondite(altura - alturaOriginal);
    }

    public bool Salir()
    {
        if (!Oculto || !EspacioLibre(salida, centroOriginal, alturaOriginal, radioOriginal) ||
            !TrayectoLibre(salida, capsula.center, capsula.height, capsula.radius))
            return false;

        RestaurarPostura(salida);
        return true;
    }

    private void RestaurarPostura(Vector3 posicion)
    {
        capsula.enabled = false;
        transform.position = posicion;
        capsula.height = alturaOriginal;
        capsula.radius = radioOriginal;
        capsula.center = centroOriginal;
        capsula.skinWidth = margenOriginal;
        capsula.stepOffset = escalonOriginal;
        capsula.enabled = true;
        Oculto = false;
        if (camara != null)
            camara.EstablecerAlturaEscondite(0f);
        movimiento.enabled = true;
    }

    private Vector3 CentroAgachado(float altura) =>
        capsula.center + Vector3.down * (capsula.height - altura) * 0.5f;

    private bool EspacioLibre(Vector3 lugar, Vector3 centro, float altura, float radio)
    {
        CalcularCapsula(lugar, centro, altura, ref radio, out Vector3 abajo, out Vector3 arriba);
        return !Physics.CheckCapsule(abajo, arriba, radio, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
    }

    private bool TrayectoLibre(Vector3 destino, Vector3 centro, float altura, float radio)
    {
        Vector3 origen = transform.position;
        Vector3 desplazamiento = destino - origen;
        float distancia = desplazamiento.magnitude;
        if (distancia < 0.01f)
            return true;

        CalcularCapsula(origen, centro, altura, ref radio, out Vector3 abajo, out Vector3 arriba);
        return !Physics.CapsuleCast(abajo, arriba, radio, desplazamiento / distancia, distancia,
            ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
    }

    private void CalcularCapsula(Vector3 lugar, Vector3 centro, float altura, ref float radio,
        out Vector3 abajo, out Vector3 arriba)
    {
        Vector3 escala = transform.lossyScale;
        float radioMundo = radio * Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.z));
        float tramo = Mathf.Max(0f, altura * Mathf.Abs(escala.y) * 0.5f - radioMundo);
        Vector3 centroMundo = lugar + transform.TransformVector(centro);
        abajo = centroMundo - Vector3.up * tramo;
        arriba = centroMundo + Vector3.up * tramo;
        // Dejar el margen de contacto del suelo fuera de la comprobación.
        radio = Mathf.Max(0.01f, radioMundo - 0.04f);
    }

    private void OnDisable()
    {
        if (Oculto)
            RestaurarPostura(salida);
    }
}
