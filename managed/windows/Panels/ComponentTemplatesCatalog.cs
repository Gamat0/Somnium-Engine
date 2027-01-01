// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// Os campos exibidos pela galeria geram as próprias declarações do componente.
// Assim o nome, a dica e o intervalo do Inspetor acompanham a prévia.
internal sealed record TemplateField(string Kind, string Name, string Initial, string Tip, string Range = "")
{
    public string Display => Initial.Length == 0 ? "Nenhum" :
        Kind == "Vector3" ? Initial.Replace("new Vector3", "") :
        Kind == "float" ? Initial.TrimEnd('f') : Initial;

    public string Declaration()
    {
        var attrs = $"    [Tooltip(\"{Tip}\")]";
        if (Range != "") attrs += $"\n    [Range({Range})]";
        return attrs + $"\n    public {Kind} {Name}" + (Initial == "" ? "" : " = " + Initial) + ";";
    }
}

internal sealed record ComponentTemplate(
    string Class, string Title, string Category, string Icon, string Hook,
    string Description, string[] Requirements, string Exercise,
    TemplateField[] Fields, string Body)
{
    public string Code(string name)
    {
        string fields = string.Join("\n\n", Fields.Select(f => f.Declaration()));
        string methods = string.Join("\n", Body.ReplaceLineEndings("\n").Split('\n').Select(s => s == "" ? "" : "    " + s));
        return "using Somnium;\n\npublic class " + name + " : SomniumBehaviour\n{\n" +
            fields + "\n\n" + methods + "\n}\n";
    }

    public string? Hint(JsonObject project, JsonObject? entity)
    {
        if (entity == null) return null;
        return Class switch
        {
            "ItemColetavel" when entity["collider"] == null => "Adicione um colisor ao objeto selecionado.",
            "ItemColetavel" when !entity["collider"].B("sensor") => "O gatilho deste objeto está desligado.",
            "PortaDeslizante" when entity["mesh"] == null => "Para clicar na porta, adicione uma malha.",
            "Lancador" when !project.Objects("prefabs").Any() => "Crie o prefab Projetil antes de disparar.",
            "Lancador" when !project.Objects("prefabs").Any(p => p.S("name") == "Projetil") =>
                "Defina o nome do prefab no Inspetor.",
            "LuzPulsante" or "LuzPorSinal" when entity["light"] == null => "Adicione uma luz ao objeto selecionado.",
            "Interruptor" when entity["mesh"] == null && entity["ui"] == null =>
                "Use uma malha ou um botão para receber cliques.",
            "Interruptor" => "Depois de aplicar, escolha a luz ou o grupo no campo destino.",
            "SomAoClicar" when entity["sound"] == null => "Adicione uma fonte de som ao objeto.",
            "SomAoClicar" when entity["sound"].S("asset") == "" && entity["sound"].S("tone") is "" or "none" =>
                "Escolha um clipe ou timbre para esta fonte.",
            "Placar" when entity["ui"] == null => "Escolha ou crie um texto de interface.",
            "MovimentoLivre" or "PlataformaMovel" or "PortaDeslizante"
                when entity["collider"].S("type") == "dynamic" => "Prefira um corpo cinemático para mover por Transform.",
            "OlharParaAlvo" => "Depois de aplicar, escolha o alvo no Inspetor.",
            _ => null
        };
    }
}

internal static class ComponentTemplates
{
    public static readonly ComponentTemplate[] All =
    [
        new("ItemColetavel", "Coletar um item", "Interação", "star", "OnTriggerEnter",
            "Soma pontos uma única vez quando o jogador entra no gatilho. Exibe uma mensagem e remove o item da cena.",
            ["Um colisor com Gatilho ligado no item.", "Outro corpo dinâmico com a Tag Player ou a escolhida no campo etiqueta."],
            "Atravesse o item e confira a pontuação. Para mudar o prêmio, edite pontos no Inspetor.",
            [
                new("string", "etiqueta", "\"Player\"", "Etiqueta do objeto que pode coletar"),
                new("int", "pontos", "1", "Pontos recebidos por item", "1, 100"),
                new("string", "mensagem", "\"Item coletado\"", "Texto mostrado ao coletar")
            ], """
            private bool coletado;

            void OnTriggerEnter(Collider outro)
            {
                if (coletado || !outro.CompareTag(etiqueta))
                    return;

                coletado = true;
                Game.AddScore(pontos);
                Game.Show(mensagem, 1.2f);
                Destroy(gameObject);
            }
            """),

        new("PortaDeslizante", "Abrir uma porta", "Interação", "cube", "OnInteract · OnClick",
            "Abre e fecha uma porta com um clique ou pela ação de interação. O movimento parte da posição local original.",
            ["Uma malha visível para clicar ou um jogador com controle para interagir.", "Se a porta bloquear o caminho, use um colisor cinemático."],
            "Clique na porta. Clique de novo durante o movimento para inverter a direção. Um jogador próximo também pode usar E no mapa padrão.",
            [
                new("Vector3", "deslocamento", "new Vector3(0, 3, 0)", "Distância local até a posição aberta"),
                new("float", "velocidade", "3f", "Unidades por segundo", "0.1f, 20f")
            ], """
            private Vector3 fechada;
            private bool aberta;

            void Start() => fechada = transform.position;

            void OnClick() => aberta = !aberta;
            void OnInteract() => aberta = !aberta;

            void Update()
            {
                var destino = aberta ? fechada + deslocamento : fechada;
                transform.position = Vector3.MoveTowards(
                    transform.position, destino, velocidade * Time.deltaTime);
            }
            """),

        new("Lancador", "Disparar um prefab", "Interação", "target", "Update · Instantiate",
            "Lança um projétil na direção frontal do objeto quando a ação fire é pressionada. Remove o projétil após alguns segundos.",
            ["Um prefab com o nome Projetil ou outro nome definido no Inspetor.", "Colisor dinâmico na raiz do prefab. Deixe livre a saída do lançador."],
            "Use F ou o botão principal do mouse no mapa padrão. O projétil nasce uma unidade à frente. O modelo não aplica dano.",
            [
                new("string", "prefab", "\"Projetil\"", "Nome do prefab a lançar"),
                new("float", "velocidade", "12f", "Velocidade inicial do projétil", "1f, 80f"),
                new("float", "duracao", "3f", "Segundos antes de remover o projétil", "0.1f, 10f")
            ], """
            void Update()
            {
                if (!Input.GetButtonDown("fire"))
                    return;

                var frente = transform.worldRotation * Vector3.forward;
                var origem = transform.worldPosition + frente;
                var tiro = Instantiate(prefab, origem);

                if (tiro == null)
                {
                    Debug.LogWarning("Confira o nome do prefab.");
                    return;
                }

                if (tiro.TryGetComponent<Rigidbody>(out var corpo))
                    corpo.velocity = frente * velocidade;
                else
                    Debug.LogWarning("Falta um corpo no projétil.");

                Destroy(tiro, duracao);
            }
            """),

        new("MovimentoLivre", "Mover com os eixos", "Movimento", "game", "Update · Input",
            "Move um objeto com as setas, WASD ou o analógico esquerdo. Limita o movimento diagonal para evitar ganho de velocidade.",
            ["Um objeto sem outro controle de movimento.", "Use XY para uma cena 2D ou marque planoXZ para andar sobre o chão em 3D."],
            "Segure duas direções ao mesmo tempo. Teste também um deslocamento leve com o analógico.",
            [
                new("float", "velocidade", "4f", "Velocidade máxima em unidades por segundo", "0f, 30f"),
                new("bool", "planoXZ", "false", "Mover no chão em vez do plano XY")
            ], """
            void Update()
            {
                float x = Input.GetAxisRaw("Horizontal");
                float y = Input.GetAxisRaw("Vertical");
                var direcao = planoXZ
                    ? new Vector3(x, 0, -y)
                    : new Vector3(x, y, 0);

                direcao = Vector3.ClampMagnitude(direcao, 1f);
                transform.Translate(direcao * velocidade * Time.deltaTime);
            }
            """),

        new("PlataformaMovel", "Plataforma de ida e volta", "Movimento", "animation", "FixedUpdate",
            "Percorre um segmento em ritmo constante e retorna ao início. O percurso acompanha as coordenadas do objeto pai.",
            ["Um objeto de cena. Para colisões, adicione um corpo cinemático.", "O modelo move a plataforma. Transportar personagens exige lógica própria."],
            "Com os padrões, a plataforma vai quatro unidades à direita em dois segundos. Use (0, 3, 0) para subir.",
            [
                new("Vector3", "percurso", "new Vector3(4, 0, 0)", "Deslocamento até o outro extremo"),
                new("float", "segundos", "2f", "Tempo de uma travessia", "0.1f, 30f")
            ], """
            private Vector3 inicio;
            private float tempo;

            void Start() => inicio = transform.position;

            void FixedUpdate()
            {
                tempo += Time.fixedDeltaTime;
                float fase = Mathf.PingPong(tempo / segundos, 1f);
                transform.position = Vector3.Lerp(
                    inicio, inicio + percurso, fase);
            }
            """),

        new("OlharParaAlvo", "Girar para um alvo", "Movimento", "camera", "LateUpdate · Quaternion",
            "Alinha a frente de um objeto 3D à posição de outro com uma velocidade angular máxima. O alvo pode se mover.",
            ["Dois objetos na mesma cena.", "Selecione a referência alvo no Inspetor depois de aplicar o componente."],
            "Mova o alvo para o lado e observe a rotação. Desmarque horizontal para acompanhar também a altura.",
            [
                new("GameObject", "alvo", "", "Objeto a acompanhar"),
                new("float", "grausPorSegundo", "120f", "Limite da rotação por segundo", "1f, 720f"),
                new("bool", "horizontal", "true", "Ignorar diferença de altura")
            ], """
            void LateUpdate()
            {
                if (alvo == null || !alvo.exists)
                    return;

                var direcao = alvo.transform.worldPosition
                    - transform.worldPosition;
                if (horizontal)
                    direcao.y = 0;
                if (direcao.sqrMagnitude < 0.0001f)
                    return;

                var destino = Quaternion.LookRotation(direcao);
                transform.worldRotation = Quaternion.RotateTowards(
                    transform.worldRotation, destino,
                    grausPorSegundo * Time.deltaTime);
            }
            """),

        new("LuzPulsante", "Pulsar uma luz", "Cena", "light", "Update · Light",
            "Alterna suavemente a intensidade de uma luz entre dois valores. Cada instância pode ter ritmo próprio.",
            ["Componente de luz no mesmo objeto.", "Uma superfície iluminada para observar a variação."],
            "Ajuste periodo para um segundo. A iluminação sobe do mínimo ao máximo e volta uma vez por segundo.",
            [
                new("float", "minimo", "0.5f", "Intensidade inicial", "0f, 10f"),
                new("float", "maximo", "2f", "Intensidade no meio do ciclo", "0f, 10f"),
                new("float", "periodo", "2f", "Segundos de um ciclo completo", "0.1f, 30f")
            ], """
            void Update()
            {
                if (!TryGetComponent<Light>(out var luz))
                    return;

                float fase = Time.time * 2f * Mathf.PI / periodo;
                float mistura = (1f - Mathf.Cos(fase)) * 0.5f;
                luz.intensity = Mathf.Lerp(minimo, maximo, mistura);
            }
            """),

        new("SomAoClicar", "Tocar som ao clicar", "Cena", "audio", "OnClick · AudioSource",
            "Reproduz o clipe de áudio do objeto e limita a frequência dos cliques. Também pode tocar uma vez ao iniciar.",
            ["Uma malha ou um botão de interface que receba cliques.", "Componente Som com clipe ou timbre no mesmo objeto. Desmarque Iniciar ao jogar."],
            "Clique rapidamente duas vezes e altere o intervalo mínimo. Para ouvir sons espaciais, confira a posição do ouvinte.",
            [
                new("bool", "aoIniciar", "false", "Tocar no primeiro passo"),
                new("float", "intervalo", "0.25f", "Segundos entre toques", "0f, 5f")
            ], """
            private float proximo;

            void Start()
            {
                if (aoIniciar)
                    OnClick();
            }

            void OnClick()
            {
                if (Time.time < proximo)
                    return;
                if (!TryGetComponent<AudioSource>(out var som))
                    return;

                som.Play();
                proximo = Time.time + intervalo;
            }
            """),

        new("Placar", "Exibir a pontuação", "Partida", "ui", "LateUpdate · UIElement",
            "Mostra os pontos atuais da partida em um texto da interface. Atualiza a legenda apenas quando o valor muda.",
            ["Um elemento de interface com texto no mesmo objeto.", "Uma fonte de pontos, por exemplo o modelo Coletar um item."],
            "Adicione o componente a uma legenda e colete um item. Edite o prefixo para mudar o nome do placar.",
            [
                new("string", "prefixo", "\"Pontos\"", "Texto antes da pontuação")
            ], """
            private string anterior = "";

            void LateUpdate()
            {
                string legenda = prefixo + " " + Game.score;
                if (anterior == legenda)
                    return;
                if (!TryGetComponent<UIElement>(out var texto))
                    return;

                texto.text = legenda;
                anterior = legenda;
            }
            """),

        new("ContagemRegressiva", "Contagem regressiva", "Partida", "history", "Start · Update",
            "Aguarda um tempo da simulação, exibe uma mensagem e desativa o componente. Uma opção permite terminar a partida por tempo esgotado.",
            ["Qualquer objeto que permaneça ativo durante a contagem.", "A pausa do jogo também interrompe o relógio."],
            "Defina dois segundos e inicie a partida. O aviso aparece uma única vez. Acompanhe restante no Monitor C#.",
            [
                new("float", "segundos", "15f", "Duração da contagem", "0.1f, 600f"),
                new("string", "mensagem", "\"Tempo esgotado\"", "Mensagem no fim da contagem"),
                new("bool", "encerrar", "false", "Encerrar a partida com derrota")
            ], """
            private float restante;

            void Start() => restante = segundos;

            void Update()
            {
                restante -= Time.deltaTime;
                if (restante > 0)
                    return;

                if (encerrar)
                    Game.Lose(mensagem);
                else
                    Game.Show(mensagem, 2f);
                enabled = false;
            }
            """),

        new("Interruptor", "Interruptor de luz", "Eventos", "target", "OnClick · UnityEvent",
            "Cada clique alterna o estado e envia um sinal à luz ou ao grupo escolhido.",
            ["Uma malha ou um botão para receber os cliques.", "Uma ou mais luzes com o modelo Luz por sinal."],
            "Em Ao Alternar, conecte a função dinâmica DefinirLuz. Para controlar um grupo por mensagem, use o campo destino.",
            [
                new("GameObject", "destino", "", "Luz ou grupo de luzes que recebe o sinal"),
                new("bool", "ligado", "true", "Estado inicial do interruptor")
            ], """
            public readonly Somnium.Events.UnityEvent<bool> aoAlternar = new();

            void OnEnable() => aoAlternar.AddListener(Enviar);
            void OnDisable() => aoAlternar.RemoveListener(Enviar);

            void Start() => aoAlternar.Invoke(ligado);

            void OnClick()
            {
                ligado = !ligado;
                aoAlternar.Invoke(ligado);
            }

            void Enviar(bool estado)
            {
                if (destino == null)
                {
                    if (aoAlternar.GetPersistentEventCount() == 0)
                        Debug.LogWarning("Escolha um destino ou conecte Ao Alternar no Inspetor.");
                    return;
                }
                destino.BroadcastMessage("DefinirLuz", estado);
            }
            """),

        new("LuzPorSinal", "Luz por sinal", "Eventos", "light", "BroadcastMessage · Light",
            "Recebe o sinal do interruptor. Cada luz do grupo pode ter sua própria intensidade.",
            ["Um componente Luz neste objeto.", "O modelo Interruptor de luz em um botão ou em uma malha."],
            "Escolha esta luz ou um dos seus pais como destino do interruptor. Ajuste a intensidade e teste com F5.",
            [
                new("float", "intensidade", "2f", "Intensidade da luz acesa", "0.01f, 30f")
            ], """
            public void DefinirLuz(bool ligada)
            {
                if (TryGetComponent<Light>(out var luz))
                    luz.intensity = ligada ? intensidade : 0f;
                else
                    Debug.LogWarning("Adicione uma luz a este objeto.");
            }
            """)
    ];
}
