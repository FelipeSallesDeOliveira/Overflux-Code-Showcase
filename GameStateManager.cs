using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System;
using System.Collections;

/// <summary>
/// Gerenciador Global de Estado (FSM). 
/// Atua como Single Source of Truth (Fonte Única da Verdade) para transições de cena e controle de tempo.
/// </summary>
public class GameStateManager : MonoBehaviour
{
    // ==========================================
    // 📌 1. ESTADOS DO JOGO
    // ==========================================
    public enum GameState
    {
        None,               // Inicialização nula
        Boot,               // Splash screen / Introdução
        Loading,            // Carregamento de cena ativo
        Authenticating,     // Comunicação com PlayFab/GPGS
        Menu,               // Menu principal
        Playing,            // Gameplay ativo
        Paused,             // Jogo pausado pelo jogador
        GameOver,           // Condição de derrota
        SyncingLeaderboard  // Comunicação de pontuação
    }

    // ==========================================
    // 📌 2. VARIÁVEIS GLOBAIS E EVENTOS
    // ==========================================
    public static GameStateManager Instance { get; private set; }
    public GameState CurrentState { get; private set; } = GameState.None;

    // Observer Pattern: Notifica outros sistemas quando o estado muda
    public event Action<GameState> OnStateChanged;

    private CanvasGroup _globalFadeGroup;

    // ==========================================
    // 📌 3. INICIALIZAÇÃO (SINGLETON)
    // ==========================================
    private void Awake()
    {
        // Se já existe um gerente de estado na memória, destrua este novo clone
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // 🔥 O VERDADEIRO FREIO DE MÃO (Desliga o VSync nativo para a trava funcionar)
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;

        InitializeGlobalCurtain();
    }

    /// <summary>
    /// Gera a UI de transição (Cortina Preta) via código para evitar dependência de Prefabs.
    /// </summary>
    private void InitializeGlobalCurtain()
    {
        GameObject canvasObj = new GameObject("GlobalCurtain_Canvas");
        DontDestroyOnLoad(canvasObj);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999; // Garante renderização sobre qualquer elemento

        GameObject panelObj = new GameObject("BlackPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);

        Image img = panelObj.AddComponent<Image>();
        img.color = Color.black;

        // Estica o painel para preencher a tela
        RectTransform rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        _globalFadeGroup = canvasObj.AddComponent<CanvasGroup>();
        _globalFadeGroup.alpha = 0f;
        _globalFadeGroup.blocksRaycasts = false;
        _globalFadeGroup.interactable = false;
    }

    // ==========================================
    // 📌 4. CONTROLE DE ESTADO (FSM)
    // ==========================================
    public void SetState(GameState newState)
    {
        if (CurrentState == newState) return;

        CurrentState = newState;

        switch (CurrentState)
        {
            case GameState.Playing:
            case GameState.Menu:
            case GameState.Boot:
            case GameState.Loading:
            case GameState.Authenticating:
                Time.timeScale = 1f;
                AudioListener.pause = false;
                break;

            case GameState.Paused:
                Time.timeScale = 0f;
                AudioListener.pause = true;
                break;

            case GameState.GameOver:
            case GameState.SyncingLeaderboard:
                Time.timeScale = 0f;
                AudioListener.pause = false;
                break;
        }

        // Dispara o evento de forma segura (Null-conditional operator)
        OnStateChanged?.Invoke(CurrentState);
    }

    /// <summary>
    /// Trava de segurança para inputs do jogador.
    /// </summary>
    public bool CanProcessGameplayInput()
    {
        return CurrentState == GameState.Playing;
    }

    // ==========================================
    // 📌 5. TRANSIÇÃO DE CENA (CORROTINA)
    // ==========================================
    public void ChangeScene(string sceneName, GameState stateAfterLoading)
    {
        StartCoroutine(LoadSceneRoutine(sceneName, stateAfterLoading));
    }

    private IEnumerator LoadSceneRoutine(string sceneName, GameState stateAfterLoading)
    {
        SetState(GameState.Loading);
        _globalFadeGroup.blocksRaycasts = true; // Bloqueia toques duplos acidentais

        float time = 0f;
        const float fadeDuration = 0.5f; // Constante otimizada na memória

        // 1. Fade Out (Escurecer a tela)
        while (time < fadeDuration)
        {
            time += Time.unscaledDeltaTime;
            // Otimização: Divisão direta substitui Mathf.Lerp(0, 1, t)
            _globalFadeGroup.alpha = time / fadeDuration;
            yield return null;
        }
        _globalFadeGroup.alpha = 1f;

        // 2. Carregamento Assíncrono da Cena
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
        while (!asyncLoad.isDone)
        {
            yield return null;
        }

        // 3. Aplica o novo estado
        SetState(stateAfterLoading);

        // 4. Fade In (Clarear a tela)
        time = 0f;
        while (time < fadeDuration)
        {
            time += Time.unscaledDeltaTime;
            // Otimização: Subtração direta substitui Mathf.Lerp(1, 0, t)
            _globalFadeGroup.alpha = 1f - (time / fadeDuration);
            yield return null;
        }

        _globalFadeGroup.alpha = 0f;
        _globalFadeGroup.blocksRaycasts = false; // Libera a UI
    }
}