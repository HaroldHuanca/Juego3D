using UnityEngine;

/// <summary>
/// Persiste y aplica las opciones globales del jugador (audio, cámara, VHS y pantalla)
/// entre el menú de inicio, Mundo 1 y Nivel 2 sin romper configuraciones por escena.
/// </summary>
public static class ConfiguracionJuego
{
    private const string KeyVolumenGeneral = "Cfg_VolumenGeneral";
    private const string KeyFactorMusica = "Cfg_FactorMusica";
    private const string KeyFactorEfectos = "Cfg_FactorEfectos";
    private const string KeySensibilidad = "Cfg_SensibilidadRaton";
    private const string KeyBalanceo = "Cfg_BalanceoCamara";
    private const string KeyFormato4x3 = "Cfg_FormatoCamara4x3";
    private const string KeyEfectosVHS = "Cfg_EfectosVHS";
    private const string KeyPantallaCompleta = "Cfg_PantallaCompleta";
    private const string KeyVSync = "Cfg_VSync";
    private const string KeyCalidad = "Cfg_Calidad";

    public static float VolumenGeneral
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolumenGeneral, 1f));
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyVolumenGeneral, v);
            AudioListener.volume = v;
        }
    }

    public static float FactorMusica
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyFactorMusica, 1f));
        set => PlayerPrefs.SetFloat(KeyFactorMusica, Mathf.Clamp01(value));
    }

    public static float FactorEfectos
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyFactorEfectos, 1f));
        set => PlayerPrefs.SetFloat(KeyFactorEfectos, Mathf.Clamp01(value));
    }

    public static float SensibilidadRaton
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(KeySensibilidad, 0.50f), 0.15f, 1.50f);
        set => PlayerPrefs.SetFloat(KeySensibilidad, Mathf.Clamp(value, 0.15f, 1.50f));
    }

    public static bool BalanceoCamara
    {
        get => PlayerPrefs.GetInt(KeyBalanceo, 1) == 1;
        set => PlayerPrefs.SetInt(KeyBalanceo, value ? 1 : 0);
    }

    public static bool FormatoCamara4x3
    {
        get => PlayerPrefs.GetInt(KeyFormato4x3, 0) == 1;
        set => PlayerPrefs.SetInt(KeyFormato4x3, value ? 1 : 0);
    }

    public static bool EfectosVHS
    {
        get => PlayerPrefs.GetInt(KeyEfectosVHS, 1) == 1;
        set => PlayerPrefs.SetInt(KeyEfectosVHS, value ? 1 : 0);
    }

    public static bool PantallaCompleta
    {
        get => PlayerPrefs.GetInt(KeyPantallaCompleta, Screen.fullScreen ? 1 : 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyPantallaCompleta, value ? 1 : 0);
            AplicarModoPantalla(value);
        }
    }

    public static bool VSyncActivo
    {
        get => PlayerPrefs.GetInt(KeyVSync, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeyVSync, value ? 1 : 0);
            QualitySettings.vSyncCount = value ? 1 : 0;
        }
    }

    public static int IndiceCalidad
    {
        get
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            return Mathf.Clamp(PlayerPrefs.GetInt(KeyCalidad, QualitySettings.GetQualityLevel()), 0, max);
        }
        set
        {
            int max = Mathf.Max(0, QualitySettings.names.Length - 1);
            int idx = Mathf.Clamp(value, 0, max);
            PlayerPrefs.SetInt(KeyCalidad, idx);
            if (QualitySettings.GetQualityLevel() != idx)
            {
                QualitySettings.SetQualityLevel(idx, true);
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InicializarAlArranque()
    {
        AplicarGlobales();
    }

    public static void AplicarGlobales()
    {
        AudioListener.volume = VolumenGeneral;
        QualitySettings.vSyncCount = VSyncActivo ? 1 : 0;

        int max = Mathf.Max(0, QualitySettings.names.Length - 1);
        int calidad = Mathf.Clamp(IndiceCalidad, 0, max);
        if (QualitySettings.GetQualityLevel() != calidad)
        {
            QualitySettings.SetQualityLevel(calidad, true);
        }

        if (PlayerPrefs.HasKey(KeyPantallaCompleta))
        {
            AplicarModoPantalla(PantallaCompleta);
        }
    }

    public static void Guardar()
    {
        PlayerPrefs.Save();
    }

    public static void RestablecerPorDefecto()
    {
        PlayerPrefs.DeleteKey(KeyVolumenGeneral);
        PlayerPrefs.DeleteKey(KeyFactorMusica);
        PlayerPrefs.DeleteKey(KeyFactorEfectos);
        PlayerPrefs.DeleteKey(KeySensibilidad);
        PlayerPrefs.DeleteKey(KeyBalanceo);
        PlayerPrefs.DeleteKey(KeyFormato4x3);
        PlayerPrefs.DeleteKey(KeyEfectosVHS);
        PlayerPrefs.DeleteKey(KeyPantallaCompleta);
        PlayerPrefs.DeleteKey(KeyVSync);
        PlayerPrefs.DeleteKey(KeyCalidad);
        PlayerPrefs.Save();

        AudioListener.volume = 1f;
        QualitySettings.vSyncCount = 0;
    }

    private static void AplicarModoPantalla(bool completa)
    {
        FullScreenMode objetivo = completa ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (Screen.fullScreenMode != objetivo)
        {
            Screen.fullScreenMode = objetivo;
        }
    }
}
