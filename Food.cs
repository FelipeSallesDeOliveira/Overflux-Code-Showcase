// Traz as ferramentas básicas da Unity para o nosso script
using UnityEngine;
// Traz a ferramenta de Corrotinas (Tarefas em paralelo)
using System.Collections;

// ==========================================
// 📌 PROTEÇÃO DE ARQUITETURA
// ==========================================
// Obriga a Unity a colocar esses 3 componentes na Comida caso você esqueça.
// Isso evita que o jogo quebre (Crash) por falta de física ou imagem.
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Billboard))]
public class Food : MonoBehaviour
{
    // ==========================================
    // 📌 1. TIPOS DE FRUTAS (O CARDÁPIO)
    // ==========================================
    // Cria uma lista de opções fixas para sabermos qual roupa a comida está usando
    public enum TipoDeFruta
    {
        Maca,
        Banana,
        Laranja
    }

    // ==========================================
    // 📌 2. CONFIGURAÇÕES DE NASCIMENTO (SPAWN)
    // ==========================================
    [Header("Configurações de Spawn")]
    [Tooltip("Distância máxima do centro da arena onde a comida pode nascer.")]
    [SerializeField] private float respawnRange = 45f;

    [Tooltip("Posição de emergência caso o jogo não ache um lugar vazio após 20 tentativas.")]
    [SerializeField] private Vector3 safeFallbackPosition = new Vector3(30f, 30f, 30f);

    // ==========================================
    // 📌 3. CONFIGURAÇÕES DA DIETA E EFEITOS (VFX)
    // ==========================================
    [Header("Dieta: Maçã (Comum)")]
    [SerializeField] private Sprite appleSprite; // A imagem da maçã
    [SerializeField] private float appleSize = 0.5f; // O tamanho dela na tela
    [SerializeField] private GameObject vfxAppleExplosion; // 🔥 NOVO: A explosão vermelha da maçã!

    [Header("Dieta: Banana (Rara - Fantasma)")]
    [SerializeField] private Sprite bananaSprite;
    [SerializeField] private float bananaSize = 0.8f;
    [SerializeField] private GameObject vfxBananaExplosion; // 🔥 NOVO: A explosão amarela da banana!

    [Tooltip("Qual a porcentagem de chance (0 a 100) da Banana aparecer?")]
    [Range(0f, 100f)][SerializeField] private float chanceDaBanana = 15f; // 15% de chance

    [Header("Dieta: Laranja (Super Rara - Ímã)")]
    [SerializeField] private Sprite orangeSprite;
    [SerializeField] private float orangeSize = 0.6f;
    [SerializeField] private GameObject vfxOrangeExplosion; // 🔥 NOVO: A explosão laranja!

    [Tooltip("Qual a porcentagem de chance (0 a 100) da Laranja aparecer?")]
    [Range(0f, 100f)][SerializeField] private float chanceDaLaranja = 5f; // 5% de chance

    // ==========================================
    // 📌 4. VARIÁVEIS DE ESTADO INTERNO
    // ==========================================
    private bool _wasEaten = false; // Trava de segurança para a cobra não comer a mesma fruta duas vezes no mesmo milissegundo

    // Guarda qual fruta está aparecendo na tela agora (Começa como Maçã por padrão)
    private TipoDeFruta _frutaAtual = TipoDeFruta.Maca;

    private SpriteRenderer _spriteRenderer; // O "Pintor" que desenha a fruta na tela

    // OTIMIZAÇÃO: Guarda o tempo de espera na memória RAM para não gerar lixo (Zero GC)
    private WaitForSeconds _waitToReset;

    // ==========================================
    // 📌 5. INICIALIZAÇÃO
    // ==========================================
    private void Awake()
    {
        // Garante que o colisor seja um "Gatilho" (Fantasma) para a cobra atravessar e comer, e não bater como uma parede
        GetComponent<Collider>().isTrigger = true;

        // Salva o pintor na memória para podermos trocar a roupa da fruta depois
        _spriteRenderer = GetComponent<SpriteRenderer>();

        // Cria o tempo de destranca (0.2s) uma única vez na vida para economizar bateria
        _waitToReset = new WaitForSeconds(0.2f);
    }

    private void Start()
    {
        // A primeira fruta do jogo sempre será uma maçã
        SetVisualToApple();

        // Joga a maçã em um lugar aleatório da arena
        Respawn();
    }

    // ==========================================
    // 📌 6. GATILHOS DE FÍSICA (TRATAMENTO DE ERROS)
    // ==========================================
    private void OnTriggerEnter(Collider other)
    {
        // Se a comida nascer acidentalmente dentro de um planeta (Obstáculo), ela foge para outro lugar na hora!
        if (other.CompareTag(GameConstants.TAG_OBSTACLE))
        {
            Respawn();
        }
    }

    // ==========================================
    // 📌 7. LÓGICA DE ALIMENTAÇÃO E PONTUAÇÃO
    // ==========================================

    /// <summary>
    /// Esta função é chamada pelo script da Cabeça da Cobra quando ela encosta na comida.
    /// </summary>
    public void Eat(SnakeBodyManager snakeBody)
    {
        // Se já foi comida neste frame, ignora (evita dar 20 pontos de uma vez por bug de física)
        if (_wasEaten) return;
        _wasEaten = true;

        // 1. Faz o rabo da cobra crescer (Adiciona VÁRIOS pedaços por fruta)
        int gomosPorFruta = 5; // Aumente esse número para a cobra crescer mais rápido!

        for (int i = 0; i < gomosPorFruta; i++)
        {
            snakeBody.Grow();
        }

        // 2. Tenta achar o "cérebro" (Motor) da cobra para dar os super poderes
        if (snakeBody.TryGetComponent(out SnakeMovement snakeMovement))
        {
            // === SE FOR UMA BANANA ===
            if (_frutaAtual == TipoDeFruta.Banana)
            {
                if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(5); // Dá 5 pontos
                snakeMovement.ActivateGhostMode(); // Liga o poder de Fantasma
                SpawnExplosion(vfxBananaExplosion); // 🔥 Cria a explosão amarela!
            }
            // === SE FOR UMA LARANJA ===
            else if (_frutaAtual == TipoDeFruta.Laranja)
            {
                if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(10); // Dá 10 pontos
                snakeMovement.ActivateMagnetMode(); // Liga o poder do Ímã
                SpawnExplosion(vfxOrangeExplosion); // 🔥 Cria a explosão laranja!
            }
            // === SE FOR UMA MAÇÃ ===
            else
            {
                if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(1); // Dá 1 ponto
                snakeMovement.IncreaseSpeed(0.2f); // Deixa a cobra um pouquinho mais rápida
                SpawnExplosion(vfxAppleExplosion); // 🔥 Cria a explosão vermelha!
            }
        }

        // 3. Teletransporta a comida para outro lugar e gira a roleta para ver qual fruta ela vai virar
        Respawn();
    }

    // ==========================================
    // 📌 8. SISTEMA DE EFEITOS VISUAIS (VFX)
    // ==========================================

    /// <summary>
    /// Cria a explosão exata da fruta no local onde ela foi comida.
    /// </summary>
    private void SpawnExplosion(GameObject explosionPrefab)
    {
        // Se esquecermos de colocar a explosão no painel da Unity, ele ignora para não dar erro
        if (explosionPrefab == null) return;

        // Cria a explosão na posição atual da comida
        Instantiate(explosionPrefab, transform.position, Quaternion.identity);
    }

    // ==========================================
    // 📌 9. SISTEMA DE TELETRANSPORTE E ROLETA
    // ==========================================
    private void Respawn()
    {
        Vector3 randomPos = Vector3.zero;
        bool positionFound = false;
        int attempts = 0;

        // Tenta achar um lugar vazio no espaço até 20 vezes
        while (!positionFound && attempts < 20)
        {
            // Sorteia um ponto qualquer dentro de uma esfera gigante
            randomPos = Random.insideUnitSphere * respawnRange;

            // Cria uma "bolha" invisível de 3 metros. Se não bater em nada, achamos um lugar seguro!
            if (!Physics.CheckSphere(randomPos, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                positionFound = true;
            }
            attempts++; // Conta quantas vezes tentamos para não travar o jogo em um loop infinito
        }

        // Teletransporta a comida. Se não achou lugar seguro, vai para a posição de emergência.
        transform.position = positionFound ? randomPos : safeFallbackPosition;

        // ==========================================
        // 🎰 A MÁGICA DA ROLETA VICIADA
        // ==========================================

        // Sorteia um número quebrado de 0.0 até 100.0
        float sorteio = Random.Range(0f, 100f);

        // Se o número sorteado cair na fatia dos 5% da Laranja...
        if (sorteio <= chanceDaLaranja)
        {
            SetVisualToOrange(); // Veste a roupa de Laranja
        }
        // Se não foi Laranja, mas caiu na fatia dos 15% da Banana...
        else if (sorteio <= (chanceDaLaranja + chanceDaBanana))
        {
            SetVisualToBanana(); // Veste a roupa de Banana
        }
        // Se não deu sorte em nenhuma das duas, cai na fatia gigante dos 80% da Maçã!
        else
        {
            SetVisualToApple(); // Veste a roupa de Maçã
        }

        // Inicia a rotina segura para destrancar a comida (Substitui o Invoke problemático)
        StartCoroutine(ResetFlagRoutine());
    }

    // OTIMIZAÇÃO: Destranca a comida após 0.2 segundos sem gerar lixo na memória
    private IEnumerator ResetFlagRoutine()
    {
        yield return _waitToReset;
        _wasEaten = false; // Libera a comida para ser devorada de novo!
    }

    // ==========================================
    // 📌 10. TROCA DE ROUPAS (VISUAL)
    // ==========================================

    private void SetVisualToApple()
    {
        _frutaAtual = TipoDeFruta.Maca; // Anota na memória que somos uma maçã
        if (_spriteRenderer != null && appleSprite != null)
        {
            _spriteRenderer.sprite = appleSprite; // Troca o desenho
            transform.localScale = Vector3.one * appleSize; // Ajusta o tamanho
        }
    }

    private void SetVisualToBanana()
    {
        _frutaAtual = TipoDeFruta.Banana; // Anota na memória que somos uma banana
        if (_spriteRenderer != null && bananaSprite != null)
        {
            _spriteRenderer.sprite = bananaSprite; // Troca o desenho
            transform.localScale = Vector3.one * bananaSize; // Ajusta o tamanho
        }
    }

    private void SetVisualToOrange()
    {
        _frutaAtual = TipoDeFruta.Laranja; // Anota na memória que somos uma laranja
        if (_spriteRenderer != null && orangeSprite != null)
        {
            _spriteRenderer.sprite = orangeSprite; // Troca o desenho
            transform.localScale = Vector3.one * orangeSize; // Ajusta o tamanho
        }
    }
}