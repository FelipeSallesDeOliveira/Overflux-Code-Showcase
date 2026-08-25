using UnityEngine;
using UnityEngine.Pool; // Ferramenta nativa da Unity para reciclagem de objetos
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Gerenciador do Corpo da Cobra.
/// Otimizado para Mobile: Matemática Absoluta (Fita Métrica) e MaterialPropertyBlock.
/// Agora inclui a Cabeça em todos os efeitos visuais (Fogo, Gelo, Fantasma e Ímã).
/// </summary>
public class SnakeBodyManager : MonoBehaviour
{
    // ==========================================
    // 📌 1. CONFIGURAÇÕES VISUAIS
    // ==========================================
    [Header("Configurações Visuais")]
    [SerializeField] private GameObject bodySegmentPrefab;
    [SerializeField] private GameObject tailSegmentPrefab;
    [SerializeField] private Transform segmentsContainer;

    // ==========================================
    // 📌 2. REGRAS DE DISTÂNCIA
    // ==========================================
    [Header("Mecânica do Corpo (Distância Fixa)")]
    [SerializeField] private float distanciaEntrePedacos = 1.5f;
    [SerializeField] private float distanciaDoRabo = 1.0f;

    [Header("Segurança de Colisão")]
    [SerializeField] private int safeNeckLength = 6;

    // Guarda a distância total do histórico para não precisarmos calcular tudo do zero
    private float _totalHistoryDistance = 0f;

    // ==========================================
    // 📌 3. MEMÓRIA INTERNA E OTIMIZAÇÃO
    // ==========================================
    private struct PositionMarker
    {
        public Vector3 position;
        public Quaternion rotation;
        public PositionMarker(Vector3 pos, Quaternion rot) { position = pos; rotation = rot; }
    }

    private struct BodyNode
    {
        public Transform transform;
        public Rigidbody rb;
        public Renderer[] renderers;

        public BodyNode(Transform t)
        {
            transform = t;
            rb = t.GetComponent<Rigidbody>();
            renderers = t.GetComponentsInChildren<MeshRenderer>();
        }
    }

    private List<PositionMarker> _history = new List<PositionMarker>();
    private List<BodyNode> _bodyNodes = new List<BodyNode>();
    private BodyNode _tailNode;
    private bool _isFrozen = false;
    private ObjectPool<GameObject> _bodyPool;

    // 🔥 NOVO: Cache dos pintores da cabeça para aplicarmos os efeitos nela!
    private Renderer[] _headRenderers;

    private MaterialPropertyBlock _propBlock;
    private WaitForSeconds _freezeWait;

    private Color _corEmissaoOriginal = Color.black;
    private bool _salvouCorOriginal = false;

    private static readonly int ColorIdEmission = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorIdColor = Shader.PropertyToID("_Color");
    private static readonly int ColorIdBaseColor = Shader.PropertyToID("_BaseColor");

    // ==========================================
    // 📌 4. INICIALIZAÇÃO E POOLING
    // ==========================================
    private void Awake()
    {
        _propBlock = new MaterialPropertyBlock();
        _freezeWait = new WaitForSeconds(0.05f);

        // Salva os pintores da cabeça na memória para não pesquisar toda hora
        _headRenderers = GetComponentsInChildren<MeshRenderer>();

        _bodyPool = new ObjectPool<GameObject>(
            createFunc: () => Instantiate(bodySegmentPrefab, segmentsContainer),
            actionOnGet: (obj) => obj.SetActive(true),
            actionOnRelease: (obj) => obj.SetActive(false),
            actionOnDestroy: (obj) => Destroy(obj),
            collectionCheck: false,
            defaultCapacity: 50,
            maxSize: 200
        );
    }

    private void Start()
    {
        var pedacosIniciais = new List<GameObject>();
        for (int i = 0; i < 30; i++) pedacosIniciais.Add(_bodyPool.Get());
        foreach (var pedaco in pedacosIniciais) _bodyPool.Release(pedaco);

        CreateTail();
    }

    // ==========================================
    // 📌 5. LOOP PRINCIPAL (MOVIMENTO FÍSICO)
    // ==========================================
    private void FixedUpdate()
    {
        if (_isFrozen) return;

        RecordHistory();
        MoveBodyParts();
    }

    private void RecordHistory()
    {
        // 1. Calcula a distância APENAS do novo pedaço que a cabeça acabou de andar
        if (_history.Count > 0)
        {
            _totalHistoryDistance += Vector3.Distance(transform.position, _history[0].position);
        }

        // 2. Insere a nova posição na ponta (O Unity faz isso super rápido na RAM)
        _history.Insert(0, new PositionMarker(transform.position, transform.rotation));

        // 3. Define qual é o tamanho máximo da "fita métrica"
        float distanciaMaximaNecessaria = (_bodyNodes.Count * distanciaEntrePedacos) + distanciaDoRabo + 5f;

        // 4. A MÁGICA DE OTIMIZAÇÃO: 
        // Em vez de medir a lista toda, nós olhamos só para o final dela.
        // Se a fita está maior que o necessário, nós cortamos o último pedaço e subtraímos do total.
        while (_history.Count >= 2)
        {
            int ultimo = _history.Count - 1;
            int penultimo = _history.Count - 2;

            float distanciaDoLixo = Vector3.Distance(_history[penultimo].position, _history[ultimo].position);

            // Se eu tirar esse último pedaço, a fita ainda fica do tamanho que eu preciso?
            if (_totalHistoryDistance - distanciaDoLixo > distanciaMaximaNecessaria)
            {
                _totalHistoryDistance -= distanciaDoLixo; // Desconta do total
                _history.RemoveAt(ultimo);                // Apaga da memória
            }
            else
            {
                // A fita está do tamanho perfeito. Aborta o loop (Zero desperdício de CPU!)
                break;
            }
        }
    }

    private void MoveBodyParts()
    {
        if (_history.Count < 2) return;

        float distanciaAcumulada = 0f;
        int indiceHistorico = 0;

        for (int i = 0; i < _bodyNodes.Count; i++)
        {
            float distanciaAlvo = (i + 1) * distanciaEntrePedacos;
            bool pedacoPosicionado = false;

            while (indiceHistorico < _history.Count - 1)
            {
                float distanciaAteOProximo = Vector3.Distance(_history[indiceHistorico].position, _history[indiceHistorico + 1].position);

                if (distanciaAcumulada + distanciaAteOProximo >= distanciaAlvo)
                {
                    float t = (distanciaAlvo - distanciaAcumulada) / distanciaAteOProximo;
                    Vector3 posExata = Vector3.Lerp(_history[indiceHistorico].position, _history[indiceHistorico + 1].position, t);
                    Quaternion rotExata = Quaternion.Slerp(_history[indiceHistorico].rotation, _history[indiceHistorico + 1].rotation, t);

                    if (_bodyNodes[i].rb != null)
                    {
                        _bodyNodes[i].rb.MovePosition(posExata);
                        _bodyNodes[i].rb.MoveRotation(rotExata);
                    }
                    else
                    {
                        _bodyNodes[i].transform.position = posExata;
                        _bodyNodes[i].transform.rotation = rotExata;
                    }

                    pedacoPosicionado = true;
                    break;
                }

                distanciaAcumulada += distanciaAteOProximo;
                indiceHistorico++;
            }

            if (!pedacoPosicionado)
            {
                var ultimo = _history[_history.Count - 1];
                if (_bodyNodes[i].rb != null)
                {
                    _bodyNodes[i].rb.MovePosition(ultimo.position);
                    _bodyNodes[i].rb.MoveRotation(ultimo.rotation);
                }
                else
                {
                    _bodyNodes[i].transform.position = ultimo.position;
                    _bodyNodes[i].transform.rotation = ultimo.rotation;
                }
            }
        }

        if (_tailNode.transform != null)
        {
            float distanciaAlvoRabo = (_bodyNodes.Count * distanciaEntrePedacos) + distanciaDoRabo;
            bool raboPosicionado = false;

            while (indiceHistorico < _history.Count - 1)
            {
                float distanciaAteOProximo = Vector3.Distance(_history[indiceHistorico].position, _history[indiceHistorico + 1].position);

                if (distanciaAcumulada + distanciaAteOProximo >= distanciaAlvoRabo)
                {
                    float t = (distanciaAlvoRabo - distanciaAcumulada) / distanciaAteOProximo;
                    Vector3 posExata = Vector3.Lerp(_history[indiceHistorico].position, _history[indiceHistorico + 1].position, t);
                    Quaternion rotExata = Quaternion.Slerp(_history[indiceHistorico].rotation, _history[indiceHistorico + 1].rotation, t);

                    if (_tailNode.rb != null)
                    {
                        _tailNode.rb.MovePosition(posExata);
                        _tailNode.rb.MoveRotation(rotExata);
                    }
                    else
                    {
                        _tailNode.transform.position = posExata;
                        _tailNode.transform.rotation = rotExata;
                    }

                    raboPosicionado = true;
                    break;
                }

                distanciaAcumulada += distanciaAteOProximo;
                indiceHistorico++;
            }

            if (!raboPosicionado)
            {
                var ultimo = _history[_history.Count - 1];
                if (_tailNode.rb != null)
                {
                    _tailNode.rb.MovePosition(ultimo.position);
                    _tailNode.rb.MoveRotation(ultimo.rotation);
                }
                else
                {
                    _tailNode.transform.position = ultimo.position;
                    _tailNode.transform.rotation = ultimo.rotation;
                }
            }
        }
    }

    // ==========================================
    // 📌 6. CRESCIMENTO E DESTRUIÇÃO
    // ==========================================
    public void Grow()
    {
        if (bodySegmentPrefab == null) return;

        GameObject newSegment = _bodyPool.Get();
        newSegment.transform.localScale = bodySegmentPrefab.transform.localScale;

        if (_bodyNodes.Count > 0)
        {
            newSegment.transform.position = _bodyNodes[_bodyNodes.Count - 1].transform.position;
            newSegment.transform.rotation = _bodyNodes[_bodyNodes.Count - 1].transform.rotation;
        }
        else
        {
            newSegment.transform.position = transform.position;
            newSegment.transform.rotation = transform.rotation;
        }

        _bodyNodes.Add(new BodyNode(newSegment.transform));

        if (_bodyNodes.Count <= safeNeckLength) DisableCollider(newSegment.transform);
        else EnableCollider(newSegment.transform);
    }

    private void CreateTail()
    {
        if (tailSegmentPrefab == null) return;
        GameObject tailObj = Instantiate(tailSegmentPrefab, segmentsContainer);
        _tailNode = new BodyNode(tailObj.transform);
        DisableCollider(_tailNode.transform);
    }

    public void FreezeBody()
    {
        _isFrozen = true;
        _history.Clear();

        foreach (var node in _bodyNodes)
            if (node.rb != null) node.rb.isKinematic = true;

        if (_tailNode.rb != null) _tailNode.rb.isKinematic = true;
    }

    public void DestroyBody()
    {
        foreach (var node in _bodyNodes)
        {
            if (node.transform != null) _bodyPool.Release(node.transform.gameObject);
        }

        _bodyNodes.Clear();
        _history.Clear();

        if (_tailNode.transform != null) Destroy(_tailNode.transform.gameObject);
        _isFrozen = false;
    }

    public void ShrinkBody(float t)
    {
        float scaleMultiplier = Mathf.Lerp(1f, 0f, t);
        Vector3 newScale = bodySegmentPrefab.transform.localScale * scaleMultiplier;

        foreach (var node in _bodyNodes)
        {
            if (node.transform != null) node.transform.localScale = newScale;
        }
        if (_tailNode.transform != null && tailSegmentPrefab != null)
        {
            _tailNode.transform.localScale = tailSegmentPrefab.transform.localScale * scaleMultiplier;
        }
    }

    // ==========================================
    // 📌 7. FERRAMENTAS DE FÍSICA
    // ==========================================
    private void DisableCollider(Transform t) { if (t.TryGetComponent(out Collider col)) col.enabled = false; }
    private void EnableCollider(Transform t) { if (t.TryGetComponent(out Collider col)) col.enabled = true; }
    private void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; }

    // ==========================================
    // 📌 8. SHADERS E EFEITOS (FANTASMA E ÍMÃ)
    // ==========================================
    public void SetGhostState(bool isGhost)
    {
        int targetLayer = isGhost ? GameConstants.LAYER_GHOST : GameConstants.LAYER_PLAYER;
        foreach (var node in _bodyNodes) SetLayer(node.transform, targetLayer);
        if (_tailNode.transform != null) SetLayer(_tailNode.transform, targetLayer);

        // A cabeça também precisa mudar de camada!
        SetLayer(transform, targetLayer);
    }

    public void UpdateBodyTransparency(float alpha)
    {
        bool isTransparent = alpha < 1f;
        int targetQueue = isTransparent ? 3015 : 3010;

        foreach (var node in _bodyNodes) ApplyTransparencyBlock(node.renderers, alpha, isTransparent, targetQueue);
        ApplyTransparencyBlock(_tailNode.renderers, alpha, isTransparent, targetQueue);

        // A cabeça também fica transparente!
        ApplyTransparencyBlock(_headRenderers, alpha, isTransparent, targetQueue);
    }

    private void ApplyTransparencyBlock(Renderer[] renderers, float alpha, bool isTransparent, int targetQueue)
    {
        if (renderers == null) return;

        int targetZWrite = isTransparent ? 0 : 1;
        int targetSrcBlend = isTransparent ? (int)UnityEngine.Rendering.BlendMode.SrcAlpha : (int)UnityEngine.Rendering.BlendMode.One;
        int targetDstBlend = isTransparent ? (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (int)UnityEngine.Rendering.BlendMode.Zero;

        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;

            Color baseColor = Color.white;
            if (r.sharedMaterial != null)
            {
                if (r.sharedMaterial.HasProperty(GameConstants.COLOR_ID_BASE))
                    baseColor = r.sharedMaterial.GetColor(GameConstants.COLOR_ID_BASE);
                else if (r.sharedMaterial.HasProperty(GameConstants.COLOR_ID_MAIN))
                    baseColor = r.sharedMaterial.GetColor(GameConstants.COLOR_ID_MAIN);
            }

            r.GetPropertyBlock(_propBlock);
            baseColor.a = alpha;
            _propBlock.SetColor(GameConstants.COLOR_ID_MAIN, baseColor);
            _propBlock.SetColor(GameConstants.COLOR_ID_BASE, baseColor);
            r.SetPropertyBlock(_propBlock);

            if (r.sharedMaterial != null)
            {
                r.sharedMaterial.renderQueue = targetQueue;
                r.sharedMaterial.SetOverrideTag("RenderType", isTransparent ? "Transparent" : "Opaque");

                if (isTransparent)
                {
                    r.sharedMaterial.EnableKeyword("_ALPHABLEND_ON");
                    r.sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    if (r.sharedMaterial.HasProperty("_Mode")) r.sharedMaterial.SetFloat("_Mode", 3f);
                    if (r.sharedMaterial.HasProperty("_Surface")) r.sharedMaterial.SetFloat("_Surface", 1f);
                }
                else
                {
                    r.sharedMaterial.DisableKeyword("_ALPHABLEND_ON");
                    r.sharedMaterial.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    if (r.sharedMaterial.HasProperty("_Mode")) r.sharedMaterial.SetFloat("_Mode", 0f);
                    if (r.sharedMaterial.HasProperty("_Surface")) r.sharedMaterial.SetFloat("_Surface", 0f);
                }

                r.sharedMaterial.SetInt("_ZWrite", targetZWrite);
                r.sharedMaterial.SetInt("_SrcBlend", targetSrcBlend);
                r.sharedMaterial.SetInt("_DstBlend", targetDstBlend);
            }
        }
    }

    public void AtualizarBrilhoDoIma(Color corNeon, float intensidade, bool isFantasma = false)
    {
        if (!_salvouCorOriginal)
        {
            var r = GetComponentInChildren<Renderer>();
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(ColorIdEmission))
            {
                _corEmissaoOriginal = r.sharedMaterial.GetColor(ColorIdEmission);
            }
            _salvouCorOriginal = true;
        }

        // Agora passamos a informação do Fantasma para os blocos de pintura
        foreach (var node in _bodyNodes) AplicarBrilhoBlock(node.renderers, corNeon, intensidade, isFantasma);
        AplicarBrilhoBlock(_tailNode.renderers, corNeon, intensidade, isFantasma);
        AplicarBrilhoBlock(_headRenderers, corNeon, intensidade, isFantasma);
    }

    public void DesligarEfeitoIma()
    {
        AtualizarBrilhoDoIma(Color.black, 0f);
    }

    private void AplicarBrilhoBlock(Renderer[] renderers, Color corNeon, float intensidade, bool isFantasma)
    {
        int corBaseID = Shader.PropertyToID("_Color");
        int corBaseID2 = Shader.PropertyToID("_BaseColor");
        int corEmissaoID = Shader.PropertyToID("_EmissionColor");

        // 🔥 O SEGREDO DO VIDRO RADIOATIVO:
        // Se for fantasma (Alpha 0.3), a Unity "apaga" 70% da luz do corpo.
        // Para compensar, nós jogamos a voltagem para 50! (50 * 0.3 = 15 de luz real vazando na tela).
        float forcaRadioativa = isFantasma ? 60f : 25f;

        // Transparência: 30% no fantasma, 100% no normal
        float alphaAtual = isFantasma ? 0.3f : 1f;

        // Calcula a energia bruta que vai banhar a lataria de metal
        Color energiaPura = corNeon * forcaRadioativa;

        // Mistura a cor do metal com a energia, no ritmo da sua onda
        Color corDoMetal = Color.Lerp(new Color(1f, 1f, 1f, alphaAtual), energiaPura, intensidade);

        // Trava de segurança: Garante que a lataria continue transparente como vidro
        corDoMetal.a = alphaAtual;

        // 🔥 TRAVA DOS OLHOS: Para os olhos e cabos não cegarem o jogador com a força 50,
        // nós travamos a luz de emissão deles na força normal (25) independente do fantasma.
        Color luzFinal = (corNeon * 25f) * intensidade;

        foreach (var r in renderers)
        {
            if (r == null) continue;

            r.GetPropertyBlock(_propBlock);

            // Aplica o vidro energizado no corpo
            _propBlock.SetColor(corBaseID, corDoMetal);
            _propBlock.SetColor(corBaseID2, corDoMetal);

            // Aplica o neon puro nas luzes
            _propBlock.SetColor(corEmissaoID, luzFinal);

            r.SetPropertyBlock(_propBlock);
        }
    }

    // ==========================================
    // 📌 9. EFEITOS DE MORTE (CHOQUE, GELO E FOGO)
    // ==========================================
    public void ApplyShockToBody(GameObject shockPrefab)
    {
        if (shockPrefab == null) return;

        // Aplica o choque na cabeça, corpo e rabo
        SpawnEffect(shockPrefab, transform);
        foreach (var node in _bodyNodes) SpawnEffect(shockPrefab, node.transform);
        SpawnEffectOnTail(shockPrefab, 1);
    }

    public void ApplyFreezeSequence(GameObject freezePrefab, Color iceColor)
    {
        StartCoroutine(FreezeRoutine(freezePrefab, iceColor));
    }

    private IEnumerator FreezeRoutine(GameObject freezePrefab, Color iceColor)
    {
        // 1. Congela a cabeça primeiro
        ApplyColorAndEmissionBlock(_headRenderers, iceColor);
        if (freezePrefab != null) SpawnEffect(freezePrefab, transform);
        yield return _freezeWait;

        // 2. A onda de gelo desce pelo corpo
        foreach (var node in _bodyNodes)
        {
            if (node.transform == null) continue;
            ApplyColorAndEmissionBlock(node.renderers, iceColor);
            if (freezePrefab != null) SpawnEffect(freezePrefab, node.transform);
            yield return _freezeWait;
        }

        // 3. Congela o rabo por último
        ApplyColorAndEmissionBlock(_tailNode.renderers, iceColor);
        SpawnEffectOnTail(freezePrefab, 1);
    }

    public void ApplyBurnEffect(GameObject burnPrefab, Color burnColor)
    {
        // Pinta a cabeça de magma e solta fogo
        ApplyColorAndEmissionBlock(_headRenderers, burnColor);
        if (burnPrefab != null) SpawnEffect(burnPrefab, transform);

        // Pinta o corpo
        foreach (var node in _bodyNodes)
        {
            if (node.transform == null) continue;
            ApplyColorAndEmissionBlock(node.renderers, burnColor);
            if (burnPrefab != null) SpawnEffect(burnPrefab, node.transform);
        }

        // Pinta o rabo
        ApplyColorAndEmissionBlock(_tailNode.renderers, burnColor);
        SpawnEffectOnTail(burnPrefab, 2);
    }

    private void ApplyColorAndEmissionBlock(Renderer[] renderers, Color targetColor)
    {
        if (renderers == null) return;
        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;
            r.GetPropertyBlock(_propBlock);

            _propBlock.SetColor(GameConstants.COLOR_ID_MAIN, targetColor);
            _propBlock.SetColor(GameConstants.COLOR_ID_BASE, targetColor);
            _propBlock.SetColor(ColorIdColor, targetColor);
            _propBlock.SetColor(ColorIdBaseColor, targetColor);
            _propBlock.SetColor(ColorIdEmission, targetColor * 5f);

            r.SetPropertyBlock(_propBlock);
        }
    }

    private void SpawnEffect(GameObject prefab, Transform parent)
    {
        if (parent == null || prefab == null) return;
        var effect = Instantiate(prefab, parent.position, parent.rotation);
        effect.transform.parent = parent;
        effect.transform.localPosition = Vector3.zero;
        effect.transform.localRotation = Quaternion.identity;
    }

    private void SpawnEffectOnTail(GameObject prefab, int maxEmissions)
    {
        if (_tailNode.transform == null || prefab == null) return;
        var effect = Instantiate(prefab, _tailNode.transform.position, _tailNode.transform.rotation);
        effect.transform.parent = _tailNode.transform;
        effect.transform.localPosition = Vector3.zero;
        effect.transform.localRotation = Quaternion.identity;
    }

    public void GrudarRaboNaCabecaParaMorte()
    {
        if (segmentsContainer != null) segmentsContainer.SetParent(transform);
    }
}