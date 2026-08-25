using UnityEngine; // Traz a caixa de ferramentas básica da Unity para o nosso script.

// ==========================================
// 📌 LISTA DE TIPOS DE MORTE (ENUMERADOR)
// ==========================================
// Uma lista de nomes que o jogo usa para saber qual foi a causa da morte da cobra.
public enum DeathType
{
    Explosion, // Significa que a cobra bateu de frente com um planeta ou no próprio rabo.
    Burn,      // Significa que a cobra foi torrada pelo calor do Sol.
    Freeze     // Significa que a cobra virou um picolé em Netuno.
}

// ==========================================
// 📌 CONTROLADOR MESTRE DE MOVIMENTO
// ==========================================
// Este script agora é um especialista! Ele só cuida de acelerar, virar e estabilizar a nave.
// Se precisar de poderes ou mortes, ele apenas "telefona" para os outros scripts.

[RequireComponent(typeof(Rigidbody))] // Obriga a Unity a colocar um corpo físico na cobra para ela não ser um fantasma.
[RequireComponent(typeof(SnakeInputHandler))] // Obriga a Unity a colocar o leitor de controle (Joystick/Teclado).
public class SnakeMovement : MonoBehaviour // Transforma este código em um "Pedaço de Lego" que gruda na cobra.
{
    // ==========================================
    // 📌 CONFIGURAÇÕES DO MOTOR (INSPECTOR)
    // ==========================================
    [Header("Física e Movimento")] // Cria um título bonito no painel da Unity para organizar as opções.

    [Tooltip("Velocidade constante da cobra em metros por segundo.")] // Mostra uma dica quando passa o mouse por cima.
    [SerializeField] private float baseMoveSpeed = 5f; // A velocidade normal que a cobra voa quando o jogo começa.

    [Tooltip("Quão rápido a cobra consegue fazer curvas para os lados e para cima.")] // Dica para a rotação.
    [SerializeField] private float maxRotationSpeed = 100f; // O limite máximo de velocidade na hora de virar o volante.

    // ==========================================
    // 📌 MEMÓRIA INTERNA (CÉREBRO DA NAVE E CACHE)
    // ==========================================
    private Rigidbody _rb; // Guarda o corpo físico da cobra para podermos empurrá-la pelo espaço.
    private SnakeInputHandler _inputHandler; // Guarda o leitor do controle para sabermos para onde o jogador quer ir.

    // OTIMIZAÇÃO: Agenda telefônica direta para os outros scripts (Cache)
    private SnakeBodyManager _bodyManager; // Guarda o controlador do rabo da cobra.
    private SnakeNitro _nitroManager; // Guarda o motor de nitro
    private SnakeGhostMode _ghostManager; // Guarda o poder de atravessar paredes
    private SnakeMagnetMode _magnetManager; // Guarda o poder de puxar frutas
    private SnakeDeathHandler _deathHandler; // Guarda o médico que declara a morte

    private bool _isDead = false; // Uma trava de segurança que lembra se a cobra está viva ou morta.
    private bool _isBeingSucked = false; // Uma trava que lembra se a cobra está sendo engolida pelo buraco negro.
    private float _currentSpeedMultiplier = 1f; // Um acelerador extra (começa em 1x). O Nitro muda isso para 2x.

    // ==========================================
    // 📌 O NASCIMENTO DA COBRA (INICIALIZAÇÃO)
    // ==========================================
    private void Awake() // Roda automaticamente no exato milissegundo em que a cobra aparece na tela.
    {
        // Salva os números de telefone (Cache) de todos os pedaços da cobra logo que ela nasce.
        // Fazer isso UMA vez aqui economiza milhares de processamentos depois!
        _rb = GetComponent<Rigidbody>();
        _inputHandler = GetComponent<SnakeInputHandler>();
        _bodyManager = GetComponent<SnakeBodyManager>();
        _nitroManager = GetComponent<SnakeNitro>();
        _ghostManager = GetComponent<SnakeGhostMode>();
        _magnetManager = GetComponent<SnakeMagnetMode>();
        _deathHandler = GetComponent<SnakeDeathHandler>();

        SetupPhysics(); // Chama a função que configura as regras de gravidade e batida.

        SetLayerRecursively(gameObject, GameConstants.LAYER_PLAYER); // Coloca a cobra na "camada" certa para a física funcionar.

        if (GameStateManager.Instance != null) // Se o gerente geral do jogo existir...
        {
            GameStateManager.Instance.SetState(GameStateManager.GameState.Playing); // ...avisa ele que a partida começou!
        }
    }

    private void SetupPhysics() // Prepara as leis da física para a nossa nave.
    {
        _rb.useGravity = false; // Desliga a gravidade, afinal, estamos flutuando no espaço sideral.
        _rb.isKinematic = false; // Diz para a Unity que a cobra é um objeto sólido que pode bater nas coisas.
        _rb.interpolation = RigidbodyInterpolation.Interpolate; // Suaviza o movimento na tela para o jogo não travar (dar lag).
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // Cria um sensor ultra-rápido para a cobra não atravessar paredes.
        _rb.constraints = RigidbodyConstraints.None; // Deixa a cobra livre para girar em qualquer direção sem amarras.
        _rb.linearDamping = 10f; // Coloca um "freio a ar" natural para a cobra não escorregar como se estivesse no gelo.
    }

    // ==========================================
    // 📌 O CORAÇÃO DO JOGO (LOOP DE FÍSICA)
    // ==========================================
    private void FixedUpdate()
    {
        if (_isDead || _isBeingSucked) return;

        MoveForward();
        HandleRotationAndRoll(); // 🔥 Nova função unificada!
    }

    // ==========================================
    // 📌 LÓGICA DE MOVIMENTO E DIREÇÃO
    // ==========================================
    private void MoveForward()
    {
        float finalSpeed = baseMoveSpeed * _currentSpeedMultiplier;

        // 🔥 A MÁGICA: Nunca use 'transform.forward' na física! 
        // Usamos a rotação pura do Rigidbody multiplicada pelo eixo Z (frente).
        Vector3 direcaoDaFisica = _rb.rotation * Vector3.forward;

        Vector3 newPosition = _rb.position + direcaoDaFisica * finalSpeed * Time.fixedDeltaTime;

        _rb.MovePosition(newPosition);
    }
    private void HandleRotationAndRoll()
    {
        float yaw = _inputHandler.YawInput;
        float pitch = _inputHandler.PitchInput;

        Quaternion currentRot = _rb.rotation;

        if (Mathf.Abs(yaw) >= 0.01f || Mathf.Abs(pitch) >= 0.01f)
        {
            float dt = Time.fixedDeltaTime;
            float currentRotationSpeed = maxRotationSpeed * JoystickSensitivityManager.SensitivityMultiplier;

            // 🔥 A MÁGICA 2: Pegamos os eixos Cima e Lado direto da física, ignorando o transform visual!
            Vector3 eixoCima = currentRot * Vector3.up;
            Vector3 eixoLado = currentRot * Vector3.right;

            Quaternion yawRot = Quaternion.AngleAxis(yaw * currentRotationSpeed * dt, eixoCima);
            Quaternion pitchRot = Quaternion.AngleAxis(pitch * -currentRotationSpeed * dt, eixoLado);

            currentRot = yawRot * pitchRot * currentRot;
        }
        else
        {
            _rb.angularVelocity = Vector3.zero;
        }

        Vector3 direcaoFutura = currentRot * Vector3.forward;

        if (Mathf.Abs(Vector3.Dot(direcaoFutura, Vector3.up)) < 0.9f)
        {
            Quaternion targetRot = Quaternion.LookRotation(direcaoFutura, Vector3.up);
            currentRot = Quaternion.Slerp(currentRot, targetRot, Time.fixedDeltaTime * 2f);
        }

        _rb.MoveRotation(currentRot);
    }

    public void IncreaseSpeed(float amount) // Função usada por itens que deixam a cobra mais rápida permanentemente.
    {
        baseMoveSpeed = Mathf.Min(baseMoveSpeed + amount, 15f); // Soma a velocidade nova, mas nunca deixa passar do limite de 15.
    }

    public void AlterarMultiplicadorDeVelocidade(float valor) // Função usada pelo script de Nitro para dobrar a velocidade temporariamente.
    {
        _currentSpeedMultiplier = valor; // Troca o acelerador extra pelo valor que o Nitro mandou.
    }

    // ==========================================
    // 📌 COMUNICAÇÃO EXTERNA (PONTES DE DELEGAÇÃO SÊNIOR)
    // ==========================================
    // Agora usamos a "Agenda Telefônica" (Cache) em vez de procurar os scripts toda hora!

    public void ActivateNitro() // Alguém apertou o botão de Nitro na tela ou no teclado.
    {
        if (_nitroManager != null) _nitroManager.LigarNitro();
    }

    public bool IsNitroActive() // Alguém quer saber se a cobra está voando rápido agora.
    {
        return _nitroManager != null && _nitroManager.OMotorEstaLigado();
    }

    public void ActivateGhostMode() // Alguém mandou a cobra virar fantasma.
    {
        if (_ghostManager != null) _ghostManager.AtivarModoFantasma();
    }

    public void ActivateMagnetMode() // Alguém mandou a cobra virar um ímã.
    {
        if (_magnetManager != null) _magnetManager.AtivarModoIma();
    }

    public bool IsGhostActive() // Alguém quer saber se a cobra consegue atravessar paredes agora.
    {
        return _ghostManager != null && _ghostManager.EstaAtivo();
    }

    public void StartSuckingSequence(Vector3 center, float duration) // O buraco negro capturou a cobra.
    {
        if (_isBeingSucked || _isDead) return; // Se já está sendo sugada ou já morreu, ignora.
        _isBeingSucked = true; // Trava o volante para o jogador não conseguir fugir.

        // Chama o script de Mortes e manda ele tocar a animação de ser esmagado.
        if (_deathHandler != null) _deathHandler.IniciarSugadaDoBuracoNegro(center, duration);
    }

    public void PlayElectricDeath() // A arena mandou dar um choque na cobra.
    {
        if (_isDead) return; // Se já morreu, ignora.
        _isDead = true; // Anota na memória que morreu.
        if (_deathHandler != null) _deathHandler.MorrerPorChoque();
    }

    public void ForceStop() // A arena mandou parar o jogo sem fazer barulho.
    {
        if (_isDead) return; // Se já morreu, ignora.
        _isDead = true; // Anota na memória que morreu.
        if (_deathHandler != null) _deathHandler.MorrerSilenciosamente();
    }

    public void DeclararMorte() // O script de colisões avisou que a cobra bateu de cara em um planeta.
    {
        _isDead = true; // Anota na memória que morreu para os motores pararem de empurrar.
    }

    public bool IsDead() // Alguém quer saber se a cobra está viva.
    {
        return _isDead; // Devolve a resposta anotada na memória.
    }

    // ==========================================
    // 📌 FERRAMENTAS EXTRAS (HELPERS)
    // ==========================================
    private void SetLayerRecursively(GameObject obj, int layer) // Pega um objeto e todos os pedacinhos dele e coloca na mesma "camada".
    {
        obj.layer = layer; // Muda a camada do objeto principal.
        foreach (Transform child in obj.transform) // Procura todos os pedacinhos que estão grudados nele.
        {
            SetLayerRecursively(child.gameObject, layer); // Repete o processo para cada pedacinho encontrado.
        }
    }
}