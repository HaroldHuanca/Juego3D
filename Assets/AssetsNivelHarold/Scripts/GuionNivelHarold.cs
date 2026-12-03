using System;
using System.Collections;
using System.Collections.Generic;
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
    [SerializeField] private ControladorEnergiaHarold energia;
    [SerializeField] private ControladorAccesoHarold acceso;
    [SerializeField] private CorreoLaptopHarold monitorServidores;
    [SerializeField] private Dialogo[] dialogos = Array.Empty<Dialogo>();
    [SerializeField] private bool reproducirPrimerDialogoAlIniciar;

    [SerializeField, Min(0f)] private float esperaSenales = 30f;
    private readonly List<ObjetoInteractuable> recogibles = new();
    private readonly List<SalidaHarold> salidas = new();
    private readonly List<(Transform destino, string texto)> senales = new();
    private Camera camara;
    private GUIStyle estiloSenal;
    private float desdeObjetivo;
    private int objetivoGuiado;
    private HUDTareasMundo1 hud;
    private Coroutine dialogoActivo;
    private bool tieneHerramientas;
    private bool tieneIdBoss;
    private bool tieneLlave;
    private bool recogioOpcional;
    private bool leyoPistaOpcional;
    private bool mostrarObjetivos;
    private (int etapa, bool requisito, bool acceso, bool pc, bool opcional, bool pista, int fuentes, bool reparar, bool corteCompleto)? objetivosMostrados;

    private void Awake()
    {
        hud = GetComponent<HUDTareasMundo1>();
    }

    private void Start()
    {
        mostrarObjetivos = true;
        if (inventario != null)
        {
            inventario.InventarioCambiado += RevisarInventario;
            RevisarInventario();
        }

        foreach (ObjetoInteractuable objeto in FindObjectsByType<ObjetoInteractuable>(FindObjectsInactive.Include))
            if (objeto.gameObject.scene == gameObject.scene)
                recogibles.Add(objeto);
        foreach (SalidaHarold salida in FindObjectsByType<SalidaHarold>())
            if (salida.gameObject.scene == gameObject.scene)
                salidas.Add(salida);
        camara = Camera.main;
        ActualizarObjetivos();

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

    public void RegistrarRecogible(ObjetoInteractuable objeto) => recogibles.Add(objeto);

    public void RegistrarLectura(CorreoLaptopHarold pista)
    {
        if (pista != monitorServidores)
            leyoPistaOpcional = true;
    }

    private void LateUpdate()
    {
        if (mostrarObjetivos)
            ActualizarObjetivos();
    }

    private void RevisarInventario()
    {
        tieneHerramientas = tieneIdBoss = tieneLlave = false;
        foreach (EntradaInventario entrada in inventario.Objetos)
        {
            switch (entrada.idObjeto)
            {
                case "ToolBox": tieneHerramientas = true; break;
                case "ID_card": tieneIdBoss = true; break;
                case "Llaves": tieneLlave = true; break;
                case "Adrenalina":
                case "BotellaPildoras":
                case "Pan":
                    recogioOpcional = true;
                    break;
            }
        }
    }

    private void ActualizarObjetivos()
    {
        bool entro = acceso != null && acceso.AperturaCompleta;
        bool leyoMonitor = monitorServidores != null && monitorServidores.Leido;
        int etapa = energia == null || !energia.PrimeraReparacionCompleta ? 1 :
            !entro || !leyoMonitor ? 2 : !energia.SegundaReparacionCompleta ? 3 : !tieneLlave ? 4 : 5;
        bool requisito = etapa == 1 ? tieneHerramientas : etapa == 2 && tieneIdBoss;
        bool reparar = energia != null && energia.RequiereReparacionDeEmergencia;
        monitorServidores?.MostrarObjetoRevelado(leyoMonitor && energia != null && energia.SegundaReparacionCompleta && !tieneLlave);
        int fuentes = etapa == 5 ? energia.CantidadFuentesCortadas : 0;
        bool corteCompleto = etapa == 5 && energia.SegundoAcechoActivo;
        int guia = etapa switch
        {
            1 => tieneHerramientas ? 12 : 11,
            2 => !tieneIdBoss && !entro ? 21 : !entro ? 22 : 23,
            3 => reparar ? 31 : 30,
            4 => 40,
            _ => corteCompleto ? 51 : 50
        };
        ActualizarSenales(guia);
        var estado = (etapa, requisito, etapa == 2 && entro, etapa == 2 && leyoMonitor,
            recogioOpcional, leyoPistaOpcional, fuentes, reparar, corteCompleto);
        if (objetivosMostrados == estado)
            return;

        objetivosMostrados = estado;
        hud.LimpiarTodasLasTareas();
        hud.EstablecerTarea("harold_principal", "<b>SALIR DE LA INSTALACIÓN</b>");
        switch (etapa)
        {
            case 1:
                hud.EstablecerTarea("harold_actual", "1. Arreglar la energía");
                hud.EstablecerTarea("harold_requisito", "    1.1. Obtener caja de herramientas", tieneHerramientas);
                break;
            case 2:
                hud.EstablecerTarea("harold_actual", "2. Entrar en la sala de servidores", entro);
                hud.EstablecerTarea("harold_requisito", "    2.1. Obtener ID de acceso", tieneIdBoss);
                hud.EstablecerTarea("harold_pc", "    2.2. Leer el mensaje en la PC de servidores", leyoMonitor);
                break;
            case 3:
                hud.EstablecerTarea("harold_actual", "3. Repara nuevamente la fuente de energía para buscar las llaves");
                if (!reparar)
                    hud.EstablecerTarea("harold_paso", "    Investiga la sala de servidores");
                break;
            case 4:
                hud.EstablecerTarea("harold_actual", "4. Obtener la llave maestra");
                break;
            case 5:
                hud.EstablecerTarea("harold_actual", "5. Deshabilitar la energía para poder salir", corteCompleto);
                if (corteCompleto)
                    hud.EstablecerTarea("harold_paso", "    Equipa la llave maestra y prueba una salida");
                else if (!reparar)
                    hud.EstablecerTarea("harold_paso", $"    Fuentes deshabilitadas: {fuentes}/{energia.PuntosEnergia.Count}");
                break;
        }
        if (reparar && etapa != 3)
            hud.EstablecerTarea("harold_emergencia", "    Repara una fuente pendiente");

        hud.EstablecerTarea("harold_objetos", "6. Obtener objetos adicionales (Opcional)", recogioOpcional);
        hud.EstablecerTarea("harold_pistas", "7. Obtener pistas de la situación (Opcional)", leyoPistaOpcional);
    }

    private void ActualizarSenales(int objetivo)
    {
        if (objetivoGuiado != objetivo)
        {
            objetivoGuiado = objetivo;
            desdeObjetivo = Time.time;
        }

        senales.Clear();
        if (Time.time - desdeObjetivo < esperaSenales)
            return;

        switch (objetivo)
        {
            case 11:
                SenalarRecogible("ToolBox", "Caja de herramientas");
                break;
            case 21:
                SenalarRecogible("ID_card", "ID del jefe");
                break;
            case 22:
                senales.Add((acceso.Lector, "Lector de tarjetas"));
                break;
            case 23:
                senales.Add((monitorServidores != null ? monitorServidores.transform : null, "PC de servidores"));
                break;
            case 12:
            case 31:
            case 50:
                foreach (Transform fuente in energia.PuntosEnergia)
                    if (objetivo == 50 ? energia.PuedeCortar(fuente) : energia.PuntoDisponible(fuente))
                        senales.Add((fuente, objetivo == 50 ? "Deshabilitar energía" : "Reparar energía"));
                break;
            case 40:
                SenalarRecogible("Llaves", "Llave maestra");
                break;
            case 51:
                foreach (SalidaHarold salida in salidas)
                    if (salida != null)
                        senales.Add((salida.transform, salida.name == "Salida1" ? "Salida 1" : "Salida 2"));
                break;
        }

        // La reparación de emergencia también puede coincidir con un correo aún pendiente.
        if (objetivo == 23 && energia.RequiereReparacionDeEmergencia)
            foreach (Transform fuente in energia.PuntosEnergia)
                if (energia.PuntoDisponible(fuente))
                    senales.Add((fuente, "Reparar energía"));
    }

    private void SenalarRecogible(string id, string texto)
    {
        foreach (ObjetoInteractuable objeto in recogibles)
            if (objeto != null && objeto.Recolectable && objeto.Definicion != null && objeto.Definicion.IdObjeto == id)
                senales.Add((objeto.transform, texto));
    }

    public void CompletarEscape()
    {
        mostrarObjetivos = false;
        senales.Clear();
        hud.EstablecerTarea("harold_principal", "SALIR DE LA INSTALACIÓN", true);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || senales.Count == 0 ||
            (monitorServidores != null && monitorServidores.CorreoAbierto))
            return;

        if (camara == null)
            camara = Camera.main;
        if (camara == null)
            return;

        estiloSenal ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            normal = { textColor = new Color32(31, 24, 8, 255) }
        };

        float escala = Mathf.Clamp(Screen.height / 900f, 0.8f, 1.7f);
        estiloSenal.fontSize = Mathf.RoundToInt(21f * escala);
        float alto = 46f * escala;
        float margen = 12f * escala;

        foreach (var senal in senales)
        {
            if (senal.destino == null || !senal.destino.gameObject.activeInHierarchy)
                continue;

            Vector3 mundo = senal.destino.position + Vector3.up * 0.4f;
            Vector3 vista = camara.WorldToViewportPoint(mundo);
            Vector2 direccion = new(vista.x - 0.5f, 0.5f - vista.y);
            bool fuera = vista.z <= 0f || Mathf.Abs(direccion.x) > 0.39f || Mathf.Abs(direccion.y) > 0.38f;
            if (vista.z <= 0f)
                direccion = -direccion;
            if (fuera)
            {
                if (direccion.sqrMagnitude < 0.0001f) direccion = Vector2.down;
                direccion /= Mathf.Max(Mathf.Abs(direccion.x) / 0.39f, Mathf.Abs(direccion.y) / 0.38f);
            }

            string flecha = !fuera ? "◆" : Mathf.Abs(direccion.x) > Mathf.Abs(direccion.y)
                ? (direccion.x > 0f ? "→" : "←") : (direccion.y > 0f ? "↓" : "↑");
            float distancia = Vector3.Distance(camara.transform.position, mundo);
            var contenido = new GUIContent($"{flecha} {senal.texto} · {distancia:F0} m");
            float ancho = Mathf.Min(Screen.width - 2f * margen,
                Mathf.Max(220f * escala, estiloSenal.CalcSize(contenido).x + 28f * escala));
            float x = Mathf.Clamp((0.5f + direccion.x) * Screen.width - ancho * 0.5f,
                margen, Screen.width - ancho - margen);
            float y = Mathf.Clamp((0.5f + direccion.y) * Screen.height - alto * 0.5f,
                margen, Screen.height - alto - margen);
            var area = new Rect(x, y, ancho, alto);
            float borde = 2f * escala;
            Color tinteAnterior = GUI.color;
            GUI.color = new Color32(45, 32, 8, 255);
            GUI.DrawTexture(new Rect(x - borde, y - borde, ancho + 2f * borde, alto + 2f * borde),
                Texture2D.whiteTexture);
            GUI.color = new Color32(255, 218, 55, 255);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(area, contenido, estiloSenal);
            GUI.color = tinteAnterior;
        }
    }

    private void OnDestroy()
    {
        if (inventario != null)
            inventario.InventarioCambiado -= RevisarInventario;
    }
}
