# Scripts em Lua

Para projetos novos, comece pelo capítulo [Scripts em C#](CSharp.md). A Somnium mantém Lua 5.4.8 para projetos antigos. Cada componente Script Lua tem seu próprio estado. Duas cópias do mesmo objeto podem manter contadores e tempos de espera diferentes. O jogo lê o código da cópia incorporada ao projeto.

## Escreva um primeiro script

Selecione um cubo, abra **Janela → Lua (compatibilidade)** e clique em Adicionar script. Substitua o conteúdo pelo exemplo abaixo. Pressione F5 e acompanhe a aba Console.

```lua
local velocidade = 45

function start()
  print("Pronto para girar")
end

function update(dt)
  if pressed("use") then
    velocidade = -velocidade
    show("Sentido invertido", 1)
  end
  rotate(0, velocidade * dt, 0)
end
```

A função update recebe a duração do passo em segundos. O exemplo gira 45 graus por segundo em torno de Y. Pressione E para inverter. Em um desenho 2D, troque a última chamada por `rotate(0, 0, velocidade * dt)`.

Tab indenta. Ctrl + Espaço abre sugestões. Ctrl + F busca no script. A margem indica erros de sintaxe. Pare sobre a marca para ver a mensagem. No Console, o texto `jogo:7` indica a linha 7 do script daquele objeto.

Você pode importar .lua em UTF-8 ou exportar o texto para editar fora do aplicativo. Uma importação substitui o código atual após confirmação. Ctrl + Z no editor recupera uma versão anterior. Alterações externas só entram no projeto ao importar novamente.

## Funções chamadas pelo motor

| Nome | Momento |
| --- | --- |
| `start()` | Primeira vez que o objeto está ativo na sessão |
| `update(dt)` | A cada passo fixo de 1/60 s, antes da resolução física |
| `enter(other)` | Primeiro contato entre os dois corpos. Recebe o nome do outro objeto |
| `exit(other)` | Fim do contato enquanto as instâncias ainda existem |
| `interact(other)` | O jogador apertou Interagir e este objeto foi escolhido |
| `click()` | Um clique atingiu a malha ou botão deste objeto |

Defina apenas as funções necessárias. Para o motor encontrá-las, declare-as globais. Use `local` para dados e funções auxiliares. O código fora de funções roda ao carregar a instância.

## Entrada, tempo e visão

| Chamada | Resultado |
| --- | --- |
| `time()` | Segundos simulados desde a entrada na cena |
| `key("left")` | Verdadeiro enquanto a ação estiver pressionada |
| `pressed("jump")` | Verdadeiro no passo que recebe o toque |
| `axis("x")` e `axis("y")` | Valores entre −1 e 1. Direita e cima são positivas |
| `pointer()` | Duas coordenadas normalizadas. Centro (0, 0), direita e cima positivas |
| `range("Alvo")` | Distância tridimensional do objeto atual ao destino, ou −1 se ausente |
| `aimed("Porta", 3)` | Verdadeiro se a câmera 3D encontrar primeiro esse nome, ID ou tag dentro do alcance. Aceita texto vazio para qualquer colisor |

As ações padrão são `left`, `right`, `up`, `down`, `jump`, `use` e `fire`. Também é possível consultar códigos como `KeyT`, `Mouse0` e `ShiftLeft`. Vários scripts podem observar a mesma ação no mesmo passo. A tecla mantida não produz um novo toque até ser solta.

A mira considera as formas físicas dos objetos ativos, inclusive sensores. Ela não considera as faces individuais de um modelo nem as células de um mapa. A câmera para a mira deve ficar na raiz.

## Ler e modificar objetos

O argumento final `nome` é opcional. Quando omitido, a operação atua sobre o próprio objeto. Use o nome único de outro objeto, seu identificador ou `"$player"` para o primeiro jogador ativo. Ao usar um nome repetido, a primeira ocorrência da cena é escolhida.

| Chamada | Efeito |
| --- | --- |
| `position(nome)` | Retorna x, y e z locais |
| `get("x", nome)` | Lê um número. Uma referência ausente retorna zero |
| `set("y", 4, nome)` | Substitui o valor |
| `move(x, y, z, nome)` | Soma um deslocamento |
| `rotate(x, y, z, nome)` | Soma ângulos em graus |
| `velocity(x, y, z, nome)` | Define velocidade física em unidades por segundo |
| `impulse(x, y, z, nome)` | Soma uma variação direta de velocidade. A massa não multiplica esse valor |
| `color("#77ddff", nome)` | Altera a cor da aparência da primitiva |
| `play(nome)` | Dispara o componente de áudio |
| `animate(nome)` | Inicia ou reinicia a linha do tempo |
| `enable("Alvo", false)` | Desativa um objeto. Use true para ativar novamente |
| `destroy(nome)` | Agenda a remoção do objeto e de seus filhos no fim do passo |
| `spawn("Prefab", x, y, z)` | Insere uma cópia do prefab na posição. O primeiro passo ocorre na atualização seguinte |

Chaves de leitura e escrita para get e set incluem `x y z`, `rx ry rz`, `sx sy sz`, `vx vy vz`, `opacity` e `intensity`. Os grupos representam posição, rotação, escala, velocidade, opacidade e intensidade da luz. As chaves `grounded`, `exists`, `active` e `health` são de leitura. Estados booleanos lidos por get valem 0 ou 1. Vida pertence à partida.

## Interface, estado e cenas

| Chamada | Efeito |
| --- | --- |
| `show("Mensagem", 2)` | Exibe um texto por dois segundos |
| `print("Posição", x)` | Registra valores no Console do editor |
| `score()` | Lê o total de pontos |
| `score(5)` | Soma 5 e retorna o total |
| `damage(1)` | Reduz a vida do jogador. Ao chegar a zero, encerra a partida com derrota |
| `variable("moedas", 4)` | Escreve um valor numérico na partida |
| `variable("moedas")` | Lê o valor. O padrão é zero |
| `save("recorde", 10)` | Tenta guardar um número no perfil local. Retorna um booleano |
| `restore("recorde")` | Recupera o número ou zero |
| `scene("Fase 2")` | Agenda a entrada na cena pelo nome ou identificador |
| `restart()` | Reinicia a sessão pela cena em que começou |
| `win("Concluído!")` e `lose("Tente novamente")` | Encerram a partida e exibem o botão de reinício |

Variáveis locais pertencem à instância. `variable` atravessa as cenas, mas reiniciar limpa seu conteúdo. `save` e `restore` usam armazenamento local por projeto e perfil. O espaço de teste do editor é separado do espaço do jogo exportado. Em arquivos HTML locais, outro caminho ou outro navegador pode ter outro armazenamento. Não use esse mecanismo para segredos. Prefira gravar só em mudanças importantes.

## Exemplo 1 · moeda reutilizável

Crie um círculo e acrescente Física e colisão com Sensor ativado. Em Áudio, escolha Sino. Crie um objeto Jogador chamado **Piloto** e coloque o script abaixo na moeda.

```lua
local coletada = false

function enter(other)
  if coletada or other ~= "Piloto" then return end
  coletada = true
  local pontos = score(1)
  play()
  show("Pontos " .. pontos)
  destroy()
  if pontos >= 3 then win("Coleção completa") end
end
```

Duplique a moeda duas vezes e afaste as cópias. Uma moeda não compartilha a variável coletada com as outras.

## Exemplo 2 · porta com chave

Na chave, use um sensor e este script.

```lua
function enter(other)
  if other ~= "Piloto" then return end
  variable("chave", 1)
  show("Você pegou a chave")
  destroy()
end
```

Na porta, adicione um colisor estático, um áudio e este script.

```lua
local aberta = false

function interact(other)
  if aberta then return end
  if variable("chave") == 0 then
    show("Procure a chave")
    return
  end
  aberta = true
  play()
  move(2, 0, 0)
end
```

O teste de aberta impede que o segundo toque desloque a porta mais duas unidades. Para uma abertura suave, programe a posição X na linha do tempo, desligue Ao iniciar e substitua move por animate.

## Exemplo 3 · plataforma móvel

Crie um retângulo, adicione um corpo cinemático e use o script. A posição X alterna de direção a cada dois segundos.

```lua
function update(dt)
  local ciclo = math.floor(time() / 2)
  local sinal = ciclo % 2 == 0 and 1 or -1
  velocity(sinal * 1.5, 0, 0)
end
```

A física reconhece a colisão. O motor não aplica automaticamente atrito de transporte horizontal. Para transportar o personagem, acrescente a mesma velocidade horizontal ao jogador enquanto estiver apoiado.

## Diagnóstico e limites

O interpretador oferece funções básicas, math, string, table e utf8. Os módulos de arquivos, sistema operacional, depuração, carregamento externo e corrotinas ficam fora do ambiente. Também não há load, dofile, loadfile, pcall, xpcall, setmetatable, getmetatable ou collectgarbage.

Cada componente tem orçamento de 4 MiB e limite de 100 mil instruções de Lua por chamada. A cena aceita até 128 estados de script simultâneos, dentro da memória disponível. O editor aceita 80 mil caracteres por componente e o núcleo aceita menos de 128 KiB em UTF-8. O primeiro limite atingido prevalece. Verificar compila a sintaxe sem executar o código. Erros de execução aparecem ao jogar.

Esses limites ajudam a localizar falhas. Use projetos de origem confiável. Para acrescentar uma nova função Lua, veja o capítulo de arquitetura e os arquivos `engine/api.lua` e `engine/world.ts`.