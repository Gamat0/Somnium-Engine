# Direção de cena no Windows

Abra **Ferramentas → Direção de cena** com o jogo parado. A régua reúne os movimentos de vários objetos e uma faixa de câmera na mesma escala de tempo. A janela trabalha sobre uma cópia da cena.

## Sincronizar dois objetos

1. Escolha o primeiro objeto na barra acima da régua e clique em **+ Faixa**. Se ele já tiver uma animação com chaves, a ferramenta cria o primeiro bloco com uma cópia. Use **Importar** para trazer de uma só vez os outros clipes da cena.
2. Se a faixa estiver vazia, escolha **+ Clipe**, crie as chaves em [Animação](Animacao-e-Prefabs-Windows.md) e aplique. Também é possível copiar o clipe original de outro objeto pelos controles à direita.
3. Adicione a faixa do segundo objeto. Arraste o corpo de um bloco para deslocá-lo no tempo. Arraste uma borda para alterar a velocidade. **Velocidade 1×** recupera a duração original de cada ciclo.
4. Ajuste **Ciclos no bloco** para distribuir repetições dentro da duração escolhida. **Inverter** troca o sentido da primeira passagem. A opção **Ida e volta** do clipe inclui o retorno em cada ciclo.
5. Clique duas vezes em um bloco para editar suas chaves. Cada cópia tem suas próprias chaves. Alterar a duração do clipe no editor de curvas conserva o tamanho do bloco na sequência.
6. Use **Espaço** para conferir o movimento conjunto. O seletor de velocidade no topo afeta somente a prévia. **Repetir** vale também durante o jogo.
7. Clique em **Aplicar** para incorporar as faixas em uma única operação do histórico do projeto. **Cancelar** descarta a sessão. Salve o projeto com **Ctrl + S** na janela principal.

Uma propriedade mantém o valor inicial do objeto até seu primeiro bloco. No intervalo entre dois blocos, ela mantém o último valor animado. Quando dois blocos se tocam, o próximo assume no instante em que começa. A ferramenta recusa sobreposições na mesma faixa. Inserir ou colar um bloco procura espaço livre a partir do cursor e pode alongar a sequência.

Com **Ajustar faixas** marcado, mudar a duração da sequência redimensiona os blocos, as tomadas e os tempos das transições proporcionalmente. Sem essa opção, reduções que cortariam blocos ou tomadas são recusadas.

## Criar cortes e movimentos de câmera

1. Escolha uma câmera na lista e use **+ Câmera**. A saída precisa ser uma câmera raiz ativa, sem acompanhamento automático. O controle em primeira pessoa também precisa estar desativado. Se o objeto escolhido for incompatível, a ferramenta procura a câmera principal ou outra câmera disponível. Confira **Saída**.
2. Selecione a **Origem** e clique em **+ Tomada no cursor** no instante inicial. A origem pode ser outra câmera, inclusive uma câmera filha, ou a vista do editor quando disponível. Selecionar a própria saída recupera sua pose de autoria.
3. Avance na régua e crie outra tomada. Escolha **Corte** para uma troca imediata ou **Linear** e **Suave** para mover a câmera até a nova pose. A transição termina no instante da tomada e ocupa no máximo o intervalo após a anterior. As rotações percorrem o arco curto em cada eixo.
4. Para enquadrar diretamente na prévia, selecione uma tomada e use **Editar pose** ou **P**. Arraste com o botão esquerdo para deslocar a câmera no plano da vista e com o direito para girar. A roda move a câmera para a frente e para trás. Segure **Shift** para movimentos menores. **Esc** cancela o arraste em curso ou sai do modo de pose.
5. Use **Recapturar** para atualizar uma tomada a partir de uma origem. O instante e a transição são preservados. A captura armazena posição e rotação mundiais naquele instante. Ela continua válida se a origem for movida ou apagada.

A câmera de saída mantém a mesma projeção, campo de visão e tamanho ortográfico. Avançar uma câmera ortográfica não muda sua ampliação. Para variar o enquadramento, use posição, rotação ou escala dos objetos. Ao desativar ou remover a faixa, a câmera anterior volta a ser usada, se ainda estiver disponível.

## Navegar e editar

| Ação | Controle |
| --- | --- |
| Reproduzir ou pausar | Espaço |
| Avançar ou voltar um quadro | Setas horizontais |
| Percorrer bordas de blocos ou instantes de tomadas | Vírgula e ponto |
| Ir ao início ou ao fim | Home e End |
| Ampliar e deslocar a régua | Roda e arraste com o botão central |
| Enquadrar toda a sequência | F |
| Percorrer a lista de faixas | Roda sobre os nomes ou Shift e roda |
| Ignorar a grade de 60 quadros por segundo | Shift durante o arraste |
| Selecionar a faixa de um objeto | Clique sobre a malha na prévia |
| Adicionar clipe ou tomada | Insert |
| Copiar, recortar e colar entre faixas do mesmo tipo | Ctrl + C, Ctrl + X e Ctrl + V |
| Duplicar ou excluir a seleção | Ctrl + D e Delete |
| Desfazer ou refazer na janela | Ctrl + Z e Ctrl + Y |
| Aplicar a sequência ao projeto aberto | Ctrl + S na janela de direção |

## Gravação, conflitos e limites

A propriedade opcional `scene.director` guarda as faixas, tomadas, cópias dos clipes e vínculos por identificador. Projetos sem esse campo continuam compatíveis. **Aplicar** gera um `animator` comum por destino, iniciado automaticamente. O jogo executa os clipes pelo mesmo núcleo C++ usado na prévia. A sequência começa com a ativação de cada objeto. Um objeto desativado no início pode sair de sincronia quando for ativado mais tarde.

- O clipe original de cada objeto volta ao desativar, remover ou redirecionar a faixa. Se outro editor tiver alterado o clipe gerado, a direção detecta a divergência na próxima abertura, preserva a edição como nova base e desativa a faixa. Reative-a para gerar o movimento novamente.
- Apagar um destino deixa uma faixa desativada com seus blocos preservados. Selecione outro **Destino** ou **Saída** e marque **Ativa**. Duplicar um objeto cria uma cópia independente de seu clipe. A faixa continua ligada ao objeto original. Duplicar a cena mantendo os identificadores locais conserva os vínculos da cópia.
- A prévia usa a cena animada pelo Direct3D 12, sem executar scripts, física, regras ou navegação. Teste a partida para verificar interferências desses sistemas. Clipes automáticos fora da direção são amostrados pelo cursor da prévia e seguem seu próprio relógio no jogo.
- Há uma sequência por cena, com duração de 0,01 a 3.600 segundos, até 256 faixas de objeto, 512 blocos por faixa, 128 ciclos por bloco e 800 tomadas. Cada clipe gerado comporta até 10.000 chaves. Um trecho suave cuja chave ficou fora da régua do clipe de origem é aproximado por 128 segmentos lineares na borda recortada.
- A direção cobre objetos e tomadas de câmera. Não inclui trilhas de áudio, edição esquelética ou mistura de dois blocos de objeto sobrepostos.

## Verificação

No Windows, após `npm.cmd run native`, execute `node tests/windows-authoring.mjs --director-only` na pasta da Somnium. O teste grava, abre e valida um projeto, compara a prévia a 390 passos de jogo, verifica conflitos e recuperação de vínculos, exercita arrastes e captura duas imagens do editor em Direct3D 12 com WARP. Os arquivos ficam em uma pasta temporária dentro de `build`.
