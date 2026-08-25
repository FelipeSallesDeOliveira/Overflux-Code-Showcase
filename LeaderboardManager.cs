// 🧰 CAIXAS DE FERRAMENTAS (USINGS)
using UnityEngine;
using PlayFab; 
// Acesso ao painel principal do PlayFab
using PlayFab.ClientModels; 
// Acesso aos "Envelopes" (Requests/Results) de dados do PlayFab
using System.Collections;
using System.Collections.Generic; 
// Permite usar Listas (List<T>)
using TMPro; 
// Ferramentas de Texto Moderno (Text Mesh Pro)
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ==========================================
// 📌 O QUE ESTE SCRIPT FAZ? (RESUMO)
// ==========================================
// Imagine este script como o "Juiz do Torneio".
// 1. O Carteiro Inteligente: Quando o jogo acaba, ele pega a sua pontuação e envia para a nuvem de forma otimizada,
//    enviando a nota Global e a Regional (do seu país) em um único pacote para poupar internet.
// 2. O Locutor: Ele baixa o Top 10 Mundial e o Top 10 do seu País. Se você não estiver entre os 10 melhores, 
//    ele faz uma busca especial só para encontrar a sua posição exata e destacar o seu nome em amarelo.
// 3. O Decorador: Ele lê a sigla do seu país e vai na pasta do jogo buscar a bandeira certa para colocar de fundo!
// ==========================================

public class LeaderboardManager : MonoBehaviour
{
    // ==========================================
    // 📌 1. SINGLETON (O JUIZ ÚNICO)
    // ==========================================
    public static LeaderboardManager Instance { get; private set; }

    // ==========================================
    // 📌 2. REFERÊNCIAS DE INTERFACE (UI)
    // ==========================================
    [Header("Frente da Carta (Ranking Global)")]
    [SerializeField] private TMP_Text colunaPosicaoGlobal;
    [SerializeField] private TMP_Text colunaNomesGlobal;
    [SerializeField] private TMP_Text colunaPontosGlobal;

    [Header("Verso da Carta (Ranking Regional)")]
    [SerializeField] private TMP_Text colunaPosicaoRegional;
    [SerializeField] private TMP_Text colunaNomesRegional;
    [SerializeField] private TMP_Text colunaPontosRegional;

    [Header("Visuais (Fundo)")]
    [SerializeField] private Image imagemFundoRegional;

    // ==========================================
    // 📌 3. MEMÓRIA INTERNA E OTIMIZAÇÃO
    // ==========================================
    private string _myPlayFabID; // O seu RG na nuvem
    private int _localHighScore = 0; // O seu recorde salvo no celular
    private string _meuPais = "Global"; // Guarda a sigla do país (Ex: "BR")

    // OTIMIZAÇÃO (Zero GC): Criamos o tempo de espera apenas uma vez para não gerar lixo na Memória RAM.
    private WaitForSecondsRealtime _waitOneSecond;

    // ==========================================
    // 📌 4. INICIALIZAÇÃO
    // ==========================================
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // Reciclagem de Memória: Cria o cronômetro de 1 segundo uma única vez.
        _waitOneSecond = new WaitForSecondsRealtime(1f);
    }

    private void Start()
    {
        // Se o ID estiver vazio, tenta ler do caderno do celular (PlayerPrefs)
        if (string.IsNullOrEmpty(_myPlayFabID)) _myPlayFabID = PlayerPrefs.GetString("MyPlayFabID", "");

        // Lê qual é o seu recorde máximo que está salvo no celular
        _localHighScore = PlayerPrefs.GetInt(GameConstants.SAVE_KEY_HIGHSCORE, 0);

        // 🔥 A MÁGICA: Recupera a sigla do país (Ex: "BR") que o Detetive de Região (GoogleLoginManager) descobriu no login!
        _meuPais = PlayerPrefs.GetString("PlayerCountry", "Global");

        // Pinta a bandeira no fundo do placar regional
        CarregarBandeiraDoPais();
    }

    // Permite que outros scripts (como o Login) atualizem o nosso RG
    public void SetMyID(string id) => _myPlayFabID = id;

    // ==========================================
    // 📌 5. FLUXO DE FIM DE JOGO
    // ==========================================
    public void ProcessGameOver(int finalScore)
    {
        // Trava os botões da tela dizendo: "Calma, estou sincronizando os placares!"
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.SetState(GameStateManager.GameState.SyncingLeaderboard);

        // Verifica se a pontuação desta partida bateu o seu recorde pessoal local
        if (finalScore > _localHighScore)
        {
            _localHighScore = finalScore;
            PlayerPrefs.SetInt(GameConstants.SAVE_KEY_HIGHSCORE, _localHighScore);
            PlayerPrefs.Save();
        }

        // Escreve "Enviando..." nas 3 colunas (Posição, Nome e Pontos) da frente e do verso da carta.
        PreencherColunasNaTela(true, "", "Enviando Pontuação...", "");
        PreencherColunasNaTela(false, "", "Enviando Pontuação...", "");

        // 🔥 A CORREÇÃO SÊNIOR (O ESCUDO DO CLIENTE):
        // Nós NUNCA enviamos a pontuação da partida atual direto para o servidor.
        // Nós enviamos o recorde absoluto do celular. Se o jogador jogou offline antes, 
        // o recorde gigante dele estava guardado e agora será enviado com segurança!
        EnviarPontuacaoDupla(_localHighScore);
    }

    // ==========================================
    // 📌 6. ENVIO PARA O SERVIDOR (O CARTEIRO INTELIGENTE)
    // ==========================================
    private void EnviarPontuacaoDupla(int score)
    {
        // Se não tiver internet/PlayFab, avisa na tela e libera os botões.
        if (!PlayFabClientAPI.IsClientLoggedIn())
        {
            PreencherColunasNaTela(true, "", "Jogador Offline", "");
            PreencherColunasNaTela(false, "", "Jogador Offline", "");
            FinishSync();
            return;
        }

        // 🔥 OTIMIZAÇÃO SÊNIOR (Maximum Aggregation): 
        // Desenvolvedores juniores gastariam internet "baixando" o recorde da nuvem, comparando, e depois "subindo".
        // Como configuramos o PlayFab como "Agregação Máxima", nós simplesmente jogamos a pontuação lá! 
        // O servidor do PlayFab compara sozinho. Se for menor que a nuvem, o servidor joga no lixo sem gastar nossa CPU.

        string nomeDaEstatisticaRegional = "HighScore_" + _meuPais; // Cria o nome da tabela (Ex: "HighScore_BR")

        // Prepara o Pacote (Envelope) com a tabela Global
        var updateRequest = new UpdatePlayerStatisticsRequest
        {
            Statistics = new List<StatisticUpdate>
            {
                new StatisticUpdate { StatisticName = "HighScore", Value = score }
            }
        };

        // Se o país for válido (Não for "Global"), enfia a tabela Regional no mesmo pacote!
        if (_meuPais != "Global")
        {
            updateRequest.Statistics.Add(new StatisticUpdate { StatisticName = nomeDaEstatisticaRegional, Value = score });
        }

        // Envia o pacote duplo direto para o PlayFab (Corta o tráfego de rede e o tempo de loading pela metade!)
        PlayFabClientAPI.UpdatePlayerStatistics(updateRequest, OnScoreSent, OnError);
    }

    private void OnScoreSent(UpdatePlayerStatisticsResult result)
    {
        PreencherColunasNaTela(true, "", "Atualizando posição...", "");
        PreencherColunasNaTela(false, "", "Atualizando posição...", "");

        // Pede para o jogo conferir se o PlayFab já processou os pontos antes de baixar o placar
        StartCoroutine(CheckUntilScoreUpdatedRoutine());
    }

    // ==========================================
    // 📌 7. VERIFICADOR DE SINCRONIA
    // ==========================================
    private IEnumerator CheckUntilScoreUpdatedRoutine()
    {
        bool scoreSynced = false;
        int attempts = 0;

        // Tenta perguntar pro PlayFab até 5 vezes se ele já atualizou o ranking
        while (!scoreSynced && attempts < 5)
        {
            bool isWaitingForServer = true;

            var request = new GetLeaderboardAroundPlayerRequest { StatisticName = "HighScore", MaxResultsCount = 1 };
            PlayFabClientAPI.GetLeaderboardAroundPlayer(request, result =>
            {
                // Se o servidor respondeu com um valor igual ou maior que o nosso, a tabela já foi atualizada lá!
                if (result.Leaderboard.Count > 0 && result.Leaderboard[0].StatValue >= _localHighScore) scoreSynced = true;
                isWaitingForServer = false;
            },
            error => { isWaitingForServer = false; });

            while (isWaitingForServer) yield return null; // Espera a resposta da internet

            if (!scoreSynced)
            {
                attempts++;
                yield return _waitOneSecond; // Zero Garbage Collection! Usa o tempo reciclado.
            }
        }

        // 🔥 O PULO DO GATO: Baixa os dois placares ao mesmo tempo (Assincronamente)!
        BaixarPlacar("HighScore", true); // Baixa o Global

        if (_meuPais != "Global")
        {
            BaixarPlacar("HighScore_" + _meuPais, false); // Baixa o Regional (Ex: HighScore_BR)
        }
        else
        {
            PreencherColunasNaTela(false, "", "Região Indisponível", "");
        }
    }

    // ==========================================
    // 📌 8. DOWNLOAD DOS PLACARES (O LOCUTOR)
    // ==========================================
    private void BaixarPlacar(string nomeDaEstatistica, bool isGlobal)
    {
        // Pede os 10 melhores da tabela
        var request = new GetLeaderboardRequest
        {
            StatisticName = nomeDaEstatistica,
            StartPosition = 0,
            MaxResultsCount = 10,
            ProfileConstraints = new PlayerProfileViewConstraints { ShowDisplayName = true } // Traz o nome da pessoa junto
        };

        PlayFabClientAPI.GetLeaderboard(request,
            result => OnTop10Received(result, nomeDaEstatistica, isGlobal),
            OnError);
    }

    private void OnTop10Received(GetLeaderboardResult result, string nomeDaEstatistica, bool isGlobal)
    {
        bool userFoundInTop = false;
        string txtPos = ""; string txtNome = ""; string txtScore = "";

        // Para cada pessoa no Top 10...
        foreach (var item in result.Leaderboard)
        {
            // Se o cara não tiver nome, pega as 6 primeiras letras do ID dele para não ficar em branco
            string nome = item.DisplayName;
            if (string.IsNullOrEmpty(nome)) nome = item.PlayFabId.Substring(0, 6);

            // A posição real (Adicionamos +1 porque a programação começa a contar do Zero)
            string pos = (item.Position + 1) + "º";
            int valorExibido = item.StatValue;

            // Se for o nosso próprio jogador, pinta o texto de Amarelo (<color=yellow>)
            if (!string.IsNullOrEmpty(_myPlayFabID) && item.PlayFabId == _myPlayFabID)
            {
                userFoundInTop = true;
                txtPos += $"<color=yellow>{pos}</color>\n";
                txtNome += $"<color=yellow>{nome}</color>\n";
                txtScore += $"<color=yellow>{valorExibido}</color>\n";
            }
            else
            {
                // Se for outro jogador, deixa branco normal
                txtPos += $"{pos}\n";
                txtNome += $"{nome}\n";
                txtScore += $"{valorExibido}\n";
            }
        }

        // Se o nosso jogador for ruim e não estiver no Top 10...
        if (!userFoundInTop)
        {
            // Pede pro PlayFab procurar a posição exata dele (Ex: 1.458º lugar) e colar no fim da lista
            GetMyPosition(nomeDaEstatistica, isGlobal, txtPos, txtNome, txtScore);
        }
        else
        {
            // Se ele já for Top 10, apenas joga os textos na tela!
            PreencherColunasNaTela(isGlobal, txtPos, txtNome, txtScore);
            if (isGlobal) FinishSync(); // Libera os botões do Game Over (só libera quando o Global terminar)
        }
    }

    // Busca a posição de quem não é Top 10
    private void GetMyPosition(string nomeDaEstatistica, bool isGlobal, string currentPos, string currentNome, string currentScore)
    {
        var request = new GetLeaderboardAroundPlayerRequest
        {
            StatisticName = nomeDaEstatistica,
            MaxResultsCount = 1, // Pede apenas 1 cara: O próprio jogador!
            ProfileConstraints = new PlayerProfileViewConstraints { ShowDisplayName = true }
        };

        PlayFabClientAPI.GetLeaderboardAroundPlayer(request,
            result => OnMyPositionReceived(result, isGlobal, currentPos, currentNome, currentScore),
            OnError);
    }

    private void OnMyPositionReceived(GetLeaderboardAroundPlayerResult result, bool isGlobal, string p, string n, string s)
    {
        // Se achou o jogador no fundão da tabela, anexa ele nas colunas pintado de amarelo
        if (result.Leaderboard.Count > 0)
        {
            var me = result.Leaderboard[0];
            string nome = string.IsNullOrEmpty(me.DisplayName) ? me.PlayFabId.Substring(0, 6) : me.DisplayName;

            p += $"<color=yellow>{me.Position + 1}º</color>";
            n += $"<color=yellow>{nome}</color>";
            s += $"<color=yellow>{me.StatValue}</color>";
        }

        PreencherColunasNaTela(isGlobal, p, n, s);
        if (isGlobal) FinishSync();
    }

    // ==========================================
    // 📌 9. ATUALIZAÇÃO DE INTERFACE E ERROS
    // ==========================================
    private void PreencherColunasNaTela(bool isGlobal, string p, string n, string s)
    {
        // Joga os textos de Posição (p), Nome (n) e Score (s) nas caixas de texto certas da Unity
        if (isGlobal)
        {
            if (colunaPosicaoGlobal) colunaPosicaoGlobal.text = p;
            if (colunaNomesGlobal) colunaNomesGlobal.text = n;
            if (colunaPontosGlobal) colunaPontosGlobal.text = s;
        }
        else
        {
            if (colunaPosicaoRegional) colunaPosicaoRegional.text = p;
            if (colunaNomesRegional) colunaNomesRegional.text = n;
            if (colunaPontosRegional) colunaPontosRegional.text = s;
        }
    }

    private void OnError(PlayFabError error)
    {
        Debug.LogError("[LeaderboardManager] Erro: " + error.ErrorMessage);
        PreencherColunasNaTela(true, "", "Erro de Conexão", "");
        FinishSync(); // Libera a tela mesmo se der erro (Não deixa o jogo travar)
    }

    private void FinishSync()
    {
        // Sincronização concluída! Avisa o jogo que o jogador já pode clicar nos botões de "Jogar Novamente".
        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.SetState(GameStateManager.GameState.GameOver);
        }
    }

    public void RestartGame()
    {
        // Recarrega a fase limpando a memória
        string currentScene = SceneManager.GetActiveScene().name;
        if (GameStateManager.Instance != null) GameStateManager.Instance.ChangeScene(currentScene, GameStateManager.GameState.Playing);
        else { Time.timeScale = 1f; SceneManager.LoadScene(currentScene); }
    }

    // ==========================================
    // 📌 10. O DECORADOR (SISTEMA DE BANDEIRAS)
    // ==========================================
    private void CarregarBandeiraDoPais()
    {
        // Se não tiver país definido ou esquecermos de linkar a imagem do fundo lá na Unity, aborta (Early Exit)
        if (_meuPais == "Global" || imagemFundoRegional == null) return;

        // 🔥 CARREGAMENTO DINÂMICO (Resources.Load): 
        // Em vez de colocar 190 bandeiras na memória RAM do celular, nós pedimos para a Unity 
        // ler o HD do celular e carregar APENAS a bandeira do país do jogador! (Ex: "Flags/BR")
        Sprite bandeira = Resources.Load<Sprite>($"Flags/{_meuPais}");

        if (bandeira != null)
        {
            imagemFundoRegional.sprite = bandeira;
            // A cor branca e a transparência (Alpha) que você configurou no painel da Unity vão se manter!
        }
        else
        {
            // Se o cara jogar do Polo Norte e não tiver a bandeira dele na pasta, o jogo avisa no Console e não quebra.
            Debug.LogWarning($"[Leaderboard] Bandeira não encontrada na pasta Resources/Flags para a sigla: {_meuPais}");
        }
    }
}