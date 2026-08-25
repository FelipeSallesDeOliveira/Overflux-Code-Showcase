# 🚀 Overflux — Amostra de Engenharia C# & Unity 6

> Repositório público com a curadoria de scripts e arquitetura técnica do jogo **Overflux**, desenvolvido e publicado de forma independente para plataformas **Android (Google Play)** e **WebGL (Navegador)**.

---

### 🎮 Links Oficiais do Projeto
* 🌐 **Demo Jogável no Navegador (Itch.io):** [Jogar Overflux WebGL](https://gameoliver.itch.io/overflux-web-demo)
* 🏢 **Página do Estúdio / Detalhes do Projeto:** [Game Oliver Studio](https://sites.google.com/view/game-oliver)
* 📺 **Vídeos Técnicos & Gameplay (YouTube):** [Canal Oficial](https://www.youtube.com/channel/UCG8-Y_OrFpbNZekaRzLFoBw)

---

### 🛠️ Destaques de Arquitetura & Otimização Técnica

* **Movimentação 360° sem Gimbal Lock (`SnakeMovement.cs`):**
  * Uso de física orientada por `Rigidbody` e cálculo contínuo de rotações via `Quaternion.AngleAxis` e `Quaternion.LookRotation`.
  * Prevenção de perda de grau de liberdade e desvios de interpolação angular durante curvas acentuadas em espaço tridimensional.

* **Otimização Mobile & Zero GC (`SnakeBodyManager.cs`):**
  * Implementação de **Object Pooling nativo** (`UnityEngine.Pool`) para segmentos corporais e orbes de pontuação.
  * Gravação de rastro posicional baseado em amostragem por distância métrica (`sqrMagnitude`), eliminando spikes de alocação de memória no Garbage Collector e sustentando taxas de 60 a 120 FPS em processadores ARM64.

* **Física Gravitacional Escalar (`BlackHoleGravity.cs`):**
  * Mecânica de atração newtoniana simplificada com corte de cálculo por proximidade crítica (`Event Horizon`), evitando sobrecarga de chamadas de física na CPU.

* **Backend em Nuvem & Segurança Serverless (`LeaderboardManager.cs`):**
  * Integração de placares globais com **Microsoft Azure PlayFab** e **Google Play Games Services**.
  * Autenticação segura via OAuth 2.0 (SHA-1) e política de agregação máxima (*Maximum Aggregation*), prevenindo chamadas redundantes à API e reduzindo tráfego de rede.

---

### 💻 Stack Tecnológica
* **Engine:** Unity 6 (ARM64, IL2CPP, WebGL Pipeline)
* **Linguagem:** C# (.NET Standard)
* **Backend:** Microsoft Azure PlayFab, Google Cloud Console (OAuth 2.0)
* **Design & Modelagem:** Blender, Meshy AI, Shaders customizados
* **Controle de Versão:** Git / GitHub

---

### 👨‍💻 Desenvolvedor
* **Felipe Salles de Oliveira**
* LinkedIn: [felipe-oliveira](https://www.linkedin.com/in/felipe-oliveira-3836374b/)
* E-mail: `felipesallesdeoliveira@gmail.com`
