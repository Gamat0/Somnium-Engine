# Contrato entre Somnium.dll e o mundo

O namespace é `Somnium`. A VM tem acesso aos métodos estáticos internos de `Runtime` por `InternalsVisibleTo("Somnium.VM")`. `Load(byte[] assembly)`, `Reset()`, `Sync(string json)`, `Remove(string id)`, `Tick(double delta, double time, int frame)`, `Late()` e `Event(string id, string kind, string otherId)` retornam `void`. Chame `Remove` antes de apagar o objeto do mapa e `Reset` antes de substituir a cena.

`Runtime.Call` é uma propriedade estática do tipo `Func<string,string,string,double,double,double,string>`. Argumentos na ordem `op, id, text, x, y, z`. Padrões `""` e `0`. Resposta em texto sem aspas, inclusive números. Booleanos usam `"1"` ou `"0"`. Vetores usam `"x,y,z"`. Comandos sem retorno devolvem `""`. O identificador é o do alvo, vazio para operações globais. Em logs é o do objeto que executa o callback, quando disponível.

| op | Entrada | Retorno |
| --- | --- | --- |
| find | text = nome, ID ou $player | ID, ou vazio |
| has | id, text = collider, rigidbody, mesh, sound, animator, ui, light ou camera | bool. Mapas sólidos também têm collider |
| query | id = tag ou tags, text = etiqueta | ID ou IDs separados por vírgulas |
| query | id = ray2 ou ray3, x/y/z = origem, text = máscara,sensores,alcance,dx,dy,dz | ID, distância, ponto e normal separados por `\|` ou vazio. Cada vetor usa três números com vírgulas |
| query | id = area2 ou area3, x/y/z = centro, text = máscara,sensores,raio | IDs separados por vírgulas |
| query | id = box2, box3, boxFirst2 ou boxCheck3. Centro em x/y/z e texto com máscara,sensores,hx,hy,hz,qx,qy,qz,qw,mínZ,máxZ | Lista de colisores ou um colisor. Os valores h são semieixos |
| query | id = boxCast2, boxCast3 ou variantes com All antes do número. Mesmos dados da caixa, seguidos de alcance,dx,dy,dz | Um acerto ou lista. boxContact usa as margens do conversor Unity |
| query | id = capsuleCast2, capsuleCast3 ou variantes All. Primeiro centro em x/y/z e texto de raio com alcance e direção, seguido de raio,ex,ey,ez,mínZ,máxZ | Acertos ao longo do percurso. O segundo centro é e. capsuleContact usa a margem 2D do conversor |
| query | id = bodySweep3 ou bodySweepAll3. Direção em x/y/z, texto com ID do corpo,sensores,alcance,conversão Unity | Acertos filtrados pelo corpo de origem |
| query | id = colliderRay3. Origem em x/y/z, texto com ID do alvo,alcance,dx,dy,dz | Acerto no próprio colisor ou vazio |
| query | id = areaFiltered2 ou capsuleFiltered2, mesmos argumentos de area2 e capsule2 | Sobreposições por Z crescente, com uma entrada por mapa |
| query | Sufixo opcional `:N` no id de uma consulta múltipla, com N inteiro positivo | No máximo N resultados, com o mesmo critério de ordenação da consulta completa |
| bodyGet | id do objeto, text = layer | Máscara dos 16 grupos físicos, 1 para mapa sólido sem colisor e 0 para objeto sem volume |
| bodyGet, bodySet | id do corpo 2D, text = simulated ou useAutoMass. Na escrita, valor em x | Participação na física (padrão 1) e massa calculada pela área da forma em escala (padrão 0). A leitura de mass devolve a massa efetiva |
| bodyGet, bodySet | id do colisor 2D, text = density. Na escrita, valor em x | Densidade entre 0 e 1 000 000, com padrão 1. A escrita por script vale para corpos dinâmicos com useAutoMass ativo |
| force, unityForce | id do corpo, modo em text (0, 1, 2 ou 5) e vetor em x/y/z | Força, impulso, variação de velocidade ou aceleração. A primeira forma conserva a leitura antecipada dos projetos Somnium. O impulso 2D é imediato |
| setTotalForce2D, clearForce, accumulatedForce | id do corpo, nova força em x/y ou duração de consulta em x | Substitui, limpa ou consulta a força pendente. Em 3D a duração altera a força equivalente dos impulsos |
| bodyGet, bodySet | id do corpo, text = maxLinearVelocity | Limite de velocidade 3D em x, de 0 a 1e16 |
| gravity, setGravity, bounceThreshold, setBounceThreshold | dimensão 2 ou 3 em text | Gravidade mundial em x/y/z ou limiar de restituição em x. As duas configurações são locais à partida |
| bodySleep, bodyWake, bodySleeping | id do corpo | Entra em repouso, desperta ou consulta o estado de repouso |
| queriesStartInColliders, triggerStay, collisionCallbacks | dimensão em text e estado em x | −1 consulta, 0 desliga e 1 liga. A primeira opção afeta varreduras 2D. As demais controlam eventos de gatilho e colisão 3D |
| detectCollisions | id do corpo 3D e estado em x | −1 consulta, 0 desliga e 1 liga a presença física do colisor, preservando o movimento |
| impactSpeeds | id do receptor e id do outro corpo em text | Quatro vetores separados por barra vertical, com velocidades lineares do receptor e do outro corpo, seguidas das angulares em rad/s antes do passo |
| syncTransforms, autoSyncTransforms | dimensão em x, modo em y | Publica poses ou controla a atualização automática. Para autoSync, −1 consulta, 0 desliga e 1 liga |
| contactData | id do receptor, segundo id opcional em text, incluir gatilhos se x = 1 | Linhas do último passo separadas por ponto e vírgula. Cada linha contém id do outro objeto, ponto XYZ, normal XYZ, velocidade do outro menos a própria XYZ, impulso XYZ, separação, impulsos normal e tangencial, atrito e restituição. Campos separados por vírgula. Gatilhos têm apenas id |
| bodyGet, bodySet | id do corpo, text = angularVelocity, inertiaTensor ou inertiaTensorRotation. Na escrita, vetor em x/y/z | Velocidade angular mundial em rad/s, diagonal do tensor local ou orientação local dos eixos de inércia em graus Euler YXZ. Em 2D, velocidade e inércia usam Z |
| bodyGet, bodySet | id do corpo, text = angularDamping, maxAngularVelocity, rotationLocks ou interpolation. Na escrita, valor em x | Amortecimento, limite em rad/s, máscara de travas nos eixos principais de inércia (X = 1, Y = 2 e Z = 4) ou desenho da pose (0 direto, 1 interpolado e 2 extrapolado) |
| bodyGet, bodySet | id do corpo, text = centerOfMass. Na escrita, vetor em x/y/z | Deslocamento local do centro de massa em unidades físicas, com Z = 0 em 2D. O valor automático já considera a escala do colisor. A escrita fixa o valor manual sem reaplicar a escala |
| bodyGet | id do corpo, text = worldCenterOfMass | Posição mundial do corpo somada ao deslocamento local do centro de massa girado pela orientação do corpo |
| bodyGet, bodySet | id do corpo, text = automaticCenterOfMass ou automaticInertiaTensor. Na escrita, valor em x | Cada opção controla seu próprio cálculo. O valor 0 conserva o valor atual em modo manual e 1 restaura o cálculo automático |
| bodySet | id do corpo, text = resetCenterOfMass, x = 1 | Volta a calcular o centro de massa a partir do colisor |
| bodySet | id do corpo, text = resetInertiaTensor, x = 1 | Volta a calcular a inércia com a massa e o colisor |
| torque | id do corpo, text = modo numérico de ForceMode, vetor mundial em x/y/z | Acumula torque (0), impulso angular (1), variação de velocidade angular (2) ou aceleração angular (5). O impulso 2D altera a velocidade imediatamente |
| accumulatedTorque | id do corpo, x = duração do passo em segundos | Torque acumulado equivalente em N·m. Para um impulso angular, o valor equivalente depende da duração informada |
| ignoreCollision | id e text identificam os dois objetos. x = dimensão, y = −1 para consultar, 0 para restaurar ou 1 para ignorar | Estado do par, ou −1 se não houver espaço para outro par |
| collisionMask | x = dimensão, y = índice de camada de 0 a 15, z = −1 para consultar ou máscara de permissões de 16 bits | Máscara atual da camada |
| name, tag, parent | id | nome, tag ou ID do pai |
| children | id | IDs dos filhos diretos, inclusive inativos, em ordem de cena e separados por vírgula |
| setName, setTag | id, text | |
| exists, active, activeInHierarchy, grounded, trigger | id | bool |
| enable, disable, destroy | id | |
| position, rotation, scale, getVelocity | id | vetor, Euler em graus |
| setPosition, setRotation, setScale, velocity, move, rotate, impulse | id, x, y, z | |
| movePosition, moveRotation | id do corpo, x/y/z = posição absoluta ou rotação absoluta em graus Euler YXZ | Atualiza a pose física e mantém a anterior para a interpolação visual. setPosition e setRotation reposicionam diretamente |
| color | id | mesh.color em #rrggbb |
| setColor | id, text = #rrggbb | |
| surface | id, text = canal | Metal, rugosidade, força da normal, oclusão, cor ou intensidade de emissão e recorte alfa do material |
| setSurface, setEmission | id, text = canal ou cor, x = valor ou intensidade | Atualiza a instância da cena |
| surfaceUV, setSurfaceUV | id, text = scale ou offset, x e y na escrita | Lê ou altera a escala e o deslocamento da textura em coordenadas Unity |
| propertyBlock | id, text = objeto JSON de canais ou texto vazio | Substitui ou limpa o bloco visual desse objeto. O material permanece disponível para leitura e escrita |
| opacity, intensity | id | mesh.opacity ou light.power |
| setOpacity, setIntensity | id, x | |
| uiText, setUIText | id, text no setter | ui.text no getter |
| sound, stopSound, animate | id | |
| key, pressed, released | text = código físico ou nome da ação | 1 ou 0 |
| axis | text = eixo x ou y | número |
| cursorLock | — | 0 para livre, 1 para travado ou 2 para confinado |
| cursorSetLock | x = 0, 1 ou 2 | vazio |
| cursorVisible | — | 1 ou 0 |
| cursorSetVisible | x = 1 ou 0 | vazio |
| cursorSetShape | text vazio restaura o padrão. Para uma imagem, text contém RGBA32 em Base64 com linhas do topo para a base. x e y indicam largura e altura de 1 a 64 pixels. z = coluna + linha × 256 + modo × 65536, a partir do canto superior esquerdo. O modo é 0 para Auto e 1 para ForceSoftware | vazio |
| mx, my | | número |
| aim | text = nome, tag ou ID opcional, x = alcance | bool |
| log, warn, error | id opcional, text = mensagem | |
| message | text, x = segundos | |
| save, write | text = chave, x = valor | bool para save |
| restore, read | text = chave | número |
| score | x = pontos a somar, 0 para ler | total |
| health | | vida |
| damage | x = dano | vida restante |
| spawn | text = prefab, x, y, z | ID da raiz ou vazio |
| scene, win, lose | text = cena ou mensagem | |
| restart | | |

`Sync` recebe `[{"id":"A","components":[{"id":"C","className":"Jogo.Moeda","enabled":true,"values":{"valor":3}}]}]`. Os IDs de componente pertencem a um objeto. Instâncias ausentes ficam inativas até nova sincronização ou remoção definitiva do objeto. Campos públicos mutáveis ou privados com `[SerializeField]` aceitam `bool`, `int`, `float`, `double`, `string`, `Vector2`, `Vector3`, `Color`, `GameObject`. Vetores e cores em arrays de números (RGB ou RGBA, 0 a 1), também aceitamos #rrggbb e #rrggbbaa em cores. Uma referência de objeto contém o ID ou texto vazio. Atributos públicos `SerializeField`, `HideInInspector`, `RangeAttribute(float min, float max)`, `TooltipAttribute(string tooltip)`, `HeaderAttribute(string header)`.

O tipo base é `public abstract class SomniumBehaviour : Component`. Callbacks de instância `void`, sem argumentos, públicos ou privados. `Awake`, `OnEnable`, `Start`, `FixedUpdate`, `Update`, `LateUpdate`, `OnDisable`, `OnDestroy` e `OnClick`. `OnInteract`, `OnCollisionEnter`, `OnCollisionExit`, `OnTriggerEnter` e `OnTriggerExit` também aceitam um `GameObject`. Colisões aceitam `Collision`, gatilhos aceitam `Collider`.

`Start` também aceita a assinatura `System.Collections.IEnumerator Start()`. O iterador inicia no mesmo ponto de `void Start()`. O restante das pausas usa o relógio e as fases da VM. `Tick` executa `Start`, `FixedUpdate`, corrotinas de passo fixo, `Update`, agendamentos de `Invoke`, corrotinas regulares e destruições vencidas, nessa ordem. `Late` chama `LateUpdate` e retoma esperas de fim de passo. As esperas usam os segundos simulados. `Sync` preserva tarefas das instâncias presentes e cancela as das ausentes. `Remove` e `Reset` liberam iteradores, agendamentos e referências pendentes.

`position`, `rotation` e `scale` da ponte permanecem locais ao pai. As transformações mundiais combinam essas operações com `parent` no código gerenciado. Um percurso aceita até 64 ancestrais, como a validação da cena. `Ray`, `Ray2D`, `Linecast` e `CheckSphere` aproveitam o comando `query`. Os dados do projeto e a assinatura da ponte continuam os mesmos.

Os resultados físicos codificam cada colisor como `id@tipo`. Um acerto contém `id@tipo|distância|ponto|normal`. As listas de acertos usam ponto e vírgula entre elementos. A ponte mantém apenas a entrada de menor distância por mapa. A matriz de camadas e os pares ficam no mundo e seguem para o núcleo por `filter_buffer` a cada passo. A tabela de corpos continua com 32 valores por objeto.

Nas consultas com buffers, a VM gerenciada lê os intervalos do texto diretamente e deixa intacta a cauda do array. A serialização de entrada e saída ainda consome memória. Quando um filtro de profundidade ou normal precisa avaliar cada acerto no C#, a VM solicita a sequência completa para evitar descartar candidatos antes da filtragem.

## Testes da biblioteca

Na raiz da Somnium, com o SDK .NET 10, execute `dotnet run --project managed/api-tests/Somnium.ApiTests.csproj -c Debug`. Os testes cobrem ciclo de vida, Inspetor, componentes nativos, consultas, matrizes, vetores, curvas, corrotinas, agendamentos e inspeção de instâncias em pausa.

Com os artefatos Release gerados por `npm.cmd run managed`, execute estes testes no runtime WebAssembly com um mundo simulado.

- `node managed/api-tests/manual.mjs` compila e executa os quatro exemplos do [manual de C#](../../docs/CSharp.md).
- `node managed/api-tests/advanced.mjs` compila e executa os quatro exemplos de [rotações, corrotinas, temporização e curvas](../../docs/CSharp-Runtime.md).

## Inspeção durante a simulação

`Bridge.MonitorScripts(string json)` delega a `Runtime.MonitorScripts` e retorna uma string JSON. O serviço Windows só aceita `op = "monitor"` no editor, com uma simulação iniciada. A fila de `NativeSession` serializa a requisição com os passos de jogo. O monitor pausa a prévia e substitui a entrada por controles neutros ao avançar. O protocolo não avalia expressões nem invoca getters do usuário.

| Comando em `data.command` | Parâmetros adicionais | Resultado |
| --- | --- | --- |
| `list` | `offset` opcional | `rows` com até 512 instâncias e `total` |
| `read` | `owner`, `component`, `offset` opcional | `rows` com até 64 campos e `total` |
| `probe` | `owner`, `component`, `key` | `field` com o estado de um campo |
| `write` | `owner`, `component`, `key`, `value` | `field` após validação pelo mesmo conversor do Inspetor |

`owner` e `component` são os IDs na cena. `key` vem da leitura e inclui a classe declarante para distinguir campos herdados. `writable` identifica campos que aceitam escrita. `complete` indica se a representação é integral, e `isNull` distingue uma string nula da string vazia. Inteiros de 64 bits e decimais atravessam a ponte como texto invariante para preservar precisão. O serviço acrescenta `scene` e `frame` à resposta. A [verificação Windows](../../docs/Monitor-CSharp-Windows.md) usa essa mesma ponte.

## Composição de cenas

A ponte de `Somnium.SceneManager` usa `sceneId` e `sceneName` para resolver IDs ou nomes, `sceneCount` e `sceneAt` para enumerar e `sceneLoaded` para consultar uma origem. `sceneSingle`, `sceneAdd` e `sceneUnload` respondem se a solicitação foi aceita. `sceneAdd` recebe o deslocamento em x, y e z. O mundo aplica as mudanças ao fim do passo e mantém um registro das instâncias por cena de origem. O código de `spawn` inclui o ID de quem solicitou a instância para preservar essa associação. Veja o [exemplo de uso](../../docs/Cenas-aditivas-Windows.md).
