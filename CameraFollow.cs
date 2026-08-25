using UnityEngine;
using System.Collections;

// ==========================================
// 📌 O QUE ESTE SCRIPT FAZ? (RESUMO)
// ==========================================
// Imagine este script como o "Diretor de Fotografia" do seu jogo.
// 1. Efeito de Velocidade (Nitro): Em vez de puxar a câmera para trás fisicamente (o que causa tremedeira/jitter), 
//    ele apenas "abre a lente" da câmera (FOV), criando uma sensação de velocidade absurda com 0% de lag.
// 2. O Tripé de Morte: Quando a cobra morre, o Diretor "pula do carro e finca um tripé no chão", 
//    soltando a câmera da cabeça da cobra para ela não sair girando loucamente com os destroços.
// 3. Cenas Cinematográficas: Ele controla o "Helicóptero de Notícias" (que filma a cobra morta girando em órbita) 
//    e o efeito de "Espaguetificação" (quando a câmera é sugada pelo Buraco Negro).
// ==========================================

public class CameraFollow : MonoBehaviour
{
    // ==========================================
    // 📌 VARIÁVEIS GLOBAIS (SINGLETON)
    // ==========================================
    // Permite que qualquer script chame a câmera (ex: CameraFollow.Instance.PlayNitroKickback())
    public static CameraFollow Instance { get; private set; }

    // ==========================================
    // 📌 CONFIGURAÇÕES E REFERÊNCIAS
    // ==========================================
    [Header("Alvo Principal")]
    [SerializeField] private Transform target; // A cabeça da cobra

    [Header("Efeito: Recuo do Nitro (Via Lente FOV)")]
    [Tooltip("FOV normal da câmera (O zoom padrão).")]
    [SerializeField] private float baseFOV = 60f;

    [Tooltip("FOV quando aciona o Nitro (Quanto maior, mais a tela estica e dá sensação de velocidade).")]
    [SerializeField] private float nitroFOV = 75f;

    [Tooltip("Tempo que a lente demora para abrir (O tranco da aceleração).")]
    [SerializeField] private float nitroPullBackDuration = 0.4f;

    [Tooltip("Tempo que a lente demora para fechar (Voltando ao normal).")]
    [SerializeField] private float nitroReturnDuration = 0.8f;

    [Header("Efeito: Órbita de Morte (Fogo/Gelo/Choque)")]
    [SerializeField] private float orbitPullBackSpeed = 7f; // Velocidade que a câmera se afasta dos destroços
    [SerializeField] private float orbitRotationSpeed = 30f; // Velocidade do giro do "helicóptero"
    [SerializeField] private float orbitDuration = 2f; // Quanto tempo a cena dura

    [Header("Efeito: Morte no Buraco Negro")]
    [SerializeField] private float blackHoleDuration = 3f; // Tempo total da cena do buraco negro

    [Tooltip("Estica a lente ao extremo para simular o efeito real de Espaguetificação da física.")]
    [SerializeField] private float spaghettificationFOV = 160f;

    // ==========================================
    // 📌 MEMÓRIA DE CURTO PRAZO (ESTADO INTERNO)
    // ==========================================
    private bool _isDead = false; // Trava para impedir que os efeitos rodem duas vezes
    private Coroutine _activeMovementRoutine; // Guarda a animação atual (Nitro ou Morte) para podermos cortá-la se precisar
    private CameraShaker _shaker; // O script que faz a câmera tremer
    private Camera _cam; // O componente real da câmera da Unity

    // ==========================================
    // 📌 INICIALIZAÇÃO E SHADERS
    // ==========================================
    private void Awake()
    {
        // Regra do Singleton: Só pode haver um Diretor de Câmera!
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _cam = GetComponent<Camera>();
        _shaker = GetComponent<CameraShaker>();

        if (_cam != null)
        {
            // 🔥 CÓDIGO SÊNIOR: Liga a "Visão de Profundidade" da câmera. 
            // Sem isso, shaders avançados (como o distorcedor do Buraco Negro ou a água) não funcionam no Mobile!
            _cam.depthTextureMode = DepthTextureMode.Depth;

            // Salva automaticamente o FOV que você configurou na Unity como o FOV padrão
            baseFOV = _cam.fieldOfView;
        }
    }

    // Força a câmera a sempre gerar a textura de profundidade antes de desenhar a tela (Garante Zero Bugs Visuais)
    private void OnPreCull() { if (_cam != null) _cam.depthTextureMode |= DepthTextureMode.Depth; }
    private void OnPreRender() { if (_cam != null) _cam.depthTextureMode |= DepthTextureMode.Depth; }

    // ==========================================
    // 📌 RECUO DO NITRO VIA LENTE (ZERO TREMEDEIRA)
    // ==========================================
    public void PlayNitroKickback(float duration)
    {
        if (_isDead) return; // Se morreu, não solta nitro.

        // Se já estava rolando uma animação de Nitro, corta ela e começa de novo
        if (_activeMovementRoutine != null) StopCoroutine(_activeMovementRoutine);

        _activeMovementRoutine = StartCoroutine(NitroFOVRoutine(duration));
    }

    private IEnumerator NitroFOVRoutine(float totalDuration)
    {
        if (_cam == null) yield break;

        float timer = 0f;

        // Calcula quanto tempo a lente vai ficar 100% esticada antes de começar a voltar
        float waitTime = Mathf.Max(0, totalDuration - nitroPullBackDuration - nitroReturnDuration);

        // Fase 1: Abre a lente suavemente (Dá a sensação de "tranco" e velocidade da luz)
        while (timer < nitroPullBackDuration)
        {
            timer += Time.deltaTime;
            // SmoothStep cria uma curva suave de aceleração (como o pé no acelerador)
            float t = Mathf.SmoothStep(0f, 1f, timer / nitroPullBackDuration);
            _cam.fieldOfView = Mathf.Lerp(baseFOV, nitroFOV, t);
            yield return null;
        }

        // Fase 2: Mantém a lente aberta durante o Nitro
        // Como não estamos movendo o objeto da câmera (apenas o FOV), a posição fica 100% imóvel = Zero Lag/Jitter!
        _cam.fieldOfView = nitroFOV;
        if (waitTime > 0) yield return new WaitForSeconds(waitTime);

        // Fase 3: Fecha a lente suavemente voltando ao normal (Fim do Nitro)
        timer = 0f;
        while (timer < nitroReturnDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, timer / nitroReturnDuration);
            _cam.fieldOfView = Mathf.Lerp(nitroFOV, baseFOV, t);
            yield return null;
        }

        // Garante cravado que o FOV voltou ao original
        _cam.fieldOfView = baseFOV;
    }

    // ==========================================
    // 📌 CINEMÁTICAS DE MORTE 
    // ==========================================

    // O Tripé: Solta a câmera do corpo da cobra
    public void StopFollowing()
    {
        if (_isDead) return;
        _isDead = true;

        // Para qualquer animação de Nitro que estivesse rolando
        if (_activeMovementRoutine != null)
        {
            StopCoroutine(_activeMovementRoutine);
            _activeMovementRoutine = null;
        }

        // Se a câmera é "filha" de algum objeto (como a Cabeça da Cobra)...
        if (transform.parent != null)
        {
            // Nós criamos um objeto invisível no mundo (O Tripé)
            GameObject deathPivot = new GameObject("CameraDeathPivot");
            deathPivot.transform.position = transform.parent.position;
            deathPivot.transform.rotation = transform.parent.rotation;

            // E transferimos a câmera para esse tripé. 
            // Agora a cobra pode explodir ou sumir, e a câmera vai continuar flutuando em segurança!
            transform.SetParent(deathPivot.transform);
        }
    }

    // O Helicóptero: Filma a cobra girando em órbita
    public void StartCinematicOrbit()
    {
        if (!_isDead) StopFollowing(); // Solta a câmera
        if (_shaker != null) _shaker.enabled = false; // Desliga as tremedeiras para a filmagem ficar suave

        _activeMovementRoutine = StartCoroutine(CinematicOrbitRoutine());
    }

    private IEnumerator CinematicOrbitRoutine()
    {
        if (target == null) yield break;

        float timer = 0f;
        while (timer < orbitDuration)
        {
            timer += Time.deltaTime;
            Vector3 centerPoint = target.position; // O ponto onde está o cadáver

            // Descobre a direção oposta para a câmera ir dando passos para trás
            Vector3 dir = (transform.position - centerPoint).normalized;
            transform.position += dir * orbitPullBackSpeed * Time.deltaTime;

            // Faz a câmera girar ao redor do cadáver (Como um satélite)
            transform.RotateAround(centerPoint, Vector3.up, orbitRotationSpeed * Time.deltaTime);

            // Garante que a câmera está sempre olhando para a fumaça/fogo
            transform.LookAt(centerPoint);

            yield return null;
        }
    }

    // O Ralo Cósmico: Sendo sugado pelo Buraco Negro
    public void StartBlackHoleView(Transform blackHole, Transform snake)
    {
        if (!_isDead) StopFollowing();
        if (_shaker != null) _shaker.enabled = false;

        _activeMovementRoutine = StartCoroutine(BlackHoleCameraRoutine(blackHole, snake));
    }

    private IEnumerator BlackHoleCameraRoutine(Transform blackHole, Transform snake)
    {
        float timer = 0f;
        Vector3 startPos = transform.position;
        Vector3 targetPos = blackHole.position;
        float startFOV = _cam.fieldOfView;

        // A sucção dura 70% do tempo. Os últimos 30% são para o jogador ficar no escuro sofrendo.
        float suckDuration = blackHoleDuration * 0.7f;

        while (timer < suckDuration)
        {
            timer += Time.deltaTime;
            float t = timer / suckDuration;

            // Matemátia Sênior (Ease In): Começa devagar e acelera violentamente no final
            float easeIn = t * t * t;

            // Puxa a câmera para dentro do Buraco Negro
            transform.position = Vector3.Lerp(startPos, targetPos, easeIn);

            // Estica a lente (FOV) para criar o efeito bizarro de Espaguetificação
            _cam.fieldOfView = Mathf.Lerp(startFOV, spaghettificationFOV, easeIn);

            // Continua olhando para o buraco negro enquanto não entra nele
            if (Vector3.Distance(transform.position, blackHole.position) > 1f)
            {
                transform.LookAt(blackHole.position);
            }

            yield return null;
        }

        // Crava a câmera exatamente no centro do buraco negro
        transform.position = blackHole.position;
        transform.LookAt(Vector3.zero);

        // 🔥 O TRUQUE DE MESTRE: 
        // Em vez de destruir a cobra (o que pode bugar outros scripts), 
        // nós simplesmente vendamos os olhos da câmera para a "Camada" (Layer) do jogador.
        // A cobra desaparece magicamente na escuridão!
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer != -1)
        {
            _cam.cullingMask &= ~(1 << playerLayer);
        }

        // Fica no escuro absoluto aguardando a tela de Game Over
        float remainTime = blackHoleDuration - suckDuration;
        yield return new WaitForSeconds(remainTime);
    }
}