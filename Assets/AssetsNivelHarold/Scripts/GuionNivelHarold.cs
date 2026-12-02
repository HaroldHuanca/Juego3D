using System;
using System.Collections;
using Mundo1.UI;
using UnityEngine;

[RequireComponent(typeof(HUDTareasMundo1))]
public class GuionNivelHarold : MonoBehaviour
{
    public enum Momento
    {
        Entrada,
        PuntoDeEnergia,
        PrimeraReparacion,
        PrimerAcecho,
        SegundaReparacion,
        CorreoDelJefe,
        CorreoDeLaLlave,
        ProtocoloDeSalida,
        AccesoAutorizado,
        SabotajeDisponible,
        ApagonFinal
    }

    [Serializable]
    private class Tarea
    {
        public string id;
        public string descripcion;
        [Tooltip("Se completa al recoger un objeto con esta definición. Déjalo vacío para completarla desde un evento.")]
        public DefinicionObjeto objetoObjetivo;
    }

    [Serializable]
    private class Linea
    {
        [TextArea(2, 4)] public string texto;
        [Min(0.5f)] public float segundosEnPantalla = 3f;
    }

    [Serializable]
    private class Dialogo
    {
        public string nombre;
        public Linea[] lineas;
    }

    [SerializeField] private InventarioJugador inventario;
    [SerializeField] private Tarea[] tareasIniciales = Array.Empty<Tarea>();
    [SerializeField] private Dialogo[] dialogos = Array.Empty<Dialogo>();
    [SerializeField] private bool reproducirPrimerDialogoAlIniciar;

    private HUDTareasMundo1 hud;
    private Coroutine dialogoActivo;

    private void Awake()
    {
        hud = GetComponent<HUDTareasMundo1>();
    }

    private void Start()
    {
        hud.LimpiarTodasLasTareas();
        foreach (Tarea tarea in tareasIniciales)
        {
            if (!string.IsNullOrWhiteSpace(tarea.id) && !string.IsNullOrWhiteSpace(tarea.descripcion))
                hud.EstablecerTarea(tarea.id, tarea.descripcion);
        }

        if (inventario != null)
        {
            inventario.InventarioCambiado += RevisarTareasDeRecogida;
            RevisarTareasDeRecogida();
        }

        if (reproducirPrimerDialogoAlIniciar)
            ReproducirDialogo(Momento.Entrada);
    }

    public void OcultarDialogo()
    {
        if (dialogoActivo != null)
            StopCoroutine(dialogoActivo);
        dialogoActivo = null;
        hud.OcultarSubtitulos();
    }

    public void MostrarDialogoBreve(string texto)
    {
        OcultarDialogo();
        hud.MostrarSubtitulo(texto, 3f);
    }

    public void ReproducirDialogo(Momento momento) => ReproducirDialogo((int)momento);

    public void ReproducirDialogo(int indice)
    {
        if (!isActiveAndEnabled || indice < 0 || indice >= dialogos.Length)
            return;

        Linea[] lineas = dialogos[indice].lineas;
        if (lineas == null || Array.TrueForAll(lineas, linea => string.IsNullOrWhiteSpace(linea.texto)))
            return;

        if (dialogoActivo != null)
            StopCoroutine(dialogoActivo);

        dialogoActivo = StartCoroutine(MostrarLineas(lineas));
    }

    private IEnumerator MostrarLineas(Linea[] lineas)
    {
        foreach (Linea linea in lineas)
        {
            if (string.IsNullOrWhiteSpace(linea.texto))
                continue;

            hud.MostrarSubtitulo(linea.texto, Mathf.Max(0.5f, linea.segundosEnPantalla));
            yield return new WaitUntil(() => !hud.EstaMostrandoSubtitulo);
        }

        dialogoActivo = null;
    }

    private void RevisarTareasDeRecogida()
    {
        foreach (Tarea tarea in tareasIniciales)
        {
            if (tarea.objetoObjetivo == null)
                continue;

            foreach (EntradaInventario entrada in inventario.Objetos)
            {
                if (entrada.definicion == tarea.objetoObjetivo)
                {
                    hud.MarcarTareaCompletada(tarea.id);
                    break;
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (inventario != null)
            inventario.InventarioCambiado -= RevisarTareasDeRecogida;
    }
}
