# Animação e prefabs no editor para Windows

## Animar um objeto

1. Interrompa o modo de jogo e selecione um objeto na hierarquia. Abra **Animação** na barra do editor ou em **Ferramentas**. Para reabrir um clipe, use a pasta de animações do projeto.
2. Escolha **Posição Y**, vá ao início da régua, defina o valor inicial e clique em **+ Chave**. Se a chave já existir, o campo de valor edita a seleção.
3. Dê dois cliques mais adiante na mesma trilha e altere o valor. Em **Curvas**, arraste o losango para ajustar o tempo e a altura.
4. Escolha uma transição na primeira chave. **Linear** mantém a velocidade do trecho, **Suave** acelera e desacelera e **Degrau** mantém o valor até a próxima chave.
5. Use **Espaço** para conferir a animação. Escolha a vista do editor, a câmera da cena ou **Enquadrar objeto** para acompanhá-lo. **Iniciar junto com o objeto**, **Repetir** e **Ida e volta** também valem no jogo.
6. **Aplicar** grava a alteração no documento aberto e cria uma entrada no histórico do projeto. **Cancelar** descarta a sessão. Salve o projeto com **Ctrl + S** na janela principal.

A prévia usa uma cópia da cena e um dispositivo Direct3D 12. O editor avalia o clipe selecionado pelo mesmo código C++ de interpolação do jogo. Scripts, física e os demais clipes ficam parados durante a edição. A hierarquia de transformação continua visível. Para verificar interações entre os componentes, inicie o jogo depois de aplicar as alterações.

| Operação | Controle |
| --- | --- |
| Percorrer o clipe | Arraste a régua ou use as setas horizontais |
| Início e fim | Home e End |
| Chave anterior e próxima | Vírgula e ponto |
| Ampliar e deslocar o tempo | Roda do mouse e arraste com o botão central |
| Percorrer propriedades | Roda sobre a lista de trilhas |
| Editar sem encaixe em 60 Hz | Segure Shift durante o arraste ou desmarque o encaixe |
| Copiar e colar uma chave | Ctrl + C e Ctrl + V sobre a linha do tempo |
| Duplicar em um quadro livre | Ctrl + D |
| Apagar a chave | Delete ou menu do botão direito |
| Desfazer e refazer dentro da sessão | Ctrl + Z e Ctrl + Y |
| Acompanhar o objeto | F |
| Aplicar e fechar o editor do clipe | Ctrl + S dentro da janela de animação |

Cada objeto armazena um clipe no campo `animator`. São admitidas até 10.000 chaves e duração de 0,01 a 3.600 segundos. As trilhas disponíveis incluem os três eixos de posição, rotação em graus e escala. Objetos com malha também oferecem opacidade e luzes oferecem intensidade. Ao ajustar a duração com **Ajustar chaves** marcado, os instantes mudam proporcionalmente. Com a opção desmarcada, uma redução conserva os instantes antigos, inclusive os que ficam além da régua. Aumente a duração para recuperá-los na vista. O formato atual usa curvas por trecho. Edição de ossos, tangentes Bézier e controladores de estados ficam fora desta janela.

## Reutilizar uma hierarquia com prefabs

Para editar diretamente o recurso em uma cópia separada da cena, abra o [modo de prefab](Modo-de-Prefab-Windows.md). Você pode alterar a hierarquia, os componentes e as referências antes de decidir se deseja atualizar instâncias existentes.

1. Clique com o botão direito na raiz da hierarquia e abra **Criar ou editar prefab**. Escolha **Criar prefab** e informe o nome. A hierarquia original passa a ser uma instância.
2. Na pasta **Prefabs** do projeto, abra o item para instanciá-lo na cena. Também é possível escolher o modelo pelo menu **Prefabs**. Posicione a nova raiz.
3. Selecione qualquer filho da instância. **Comparar com o prefab** lista objetos ausentes, filhos exclusivos da cena e propriedades diferentes. Selecione uma linha para localizar o objeto correspondente na hierarquia.
4. **Aplicar ao prefab** grava a hierarquia escolhida como modelo. As outras cópias conservam as alterações locais até **Atualizar todas as instâncias**. Essa atualização afeta todas as cenas e pede confirmação antes de substituir os ajustes.
5. Para descartar apenas os ajustes da instância selecionada, escolha **Reverter instância**. Para preservá-los como objetos comuns, escolha **Desvincular instância**. **Criar variante independente** cria outro modelo a partir da cópia atual, sem herança posterior das mudanças do primeiro.
6. No menu do recurso é possível localizar as instâncias, renomear o modelo ou excluí-lo. A exclusão mantém os objetos das cenas e remove os vínculos. Antes de excluir, redirecione as regras que criam instâncias desse modelo.

### O que permanece local

- Uma atualização conserva o nome, o pai, a posição e o bloqueio da raiz da instância, além das coordenadas de interface da raiz. Escala, rotação e propriedades dos filhos vêm do modelo.
- Cada objeto e componente recebe seu próprio identificador ao instanciar. A atualização reaproveita os identificadores dos objetos correspondentes, inclusive após renomear um filho.
- Alvos internos de câmeras, agentes, regras e campos C# do tipo `GameObject` acompanham as cópias. Referências externas ficam na cena de origem. O modelo deixa esses campos livres para as outras cenas. Campos de texto são preservados. Se faltarem metadados para distinguir texto de referência, compile os scripts antes de tentar de novo.
- Modelos antigos sem vínculos persistentes usam o nome e a ordem entre irmãos. O diálogo avisa quando essa associação foi necessária.
- A operação recusa remoções que quebrariam referências conhecidas ou a câmera ativa. Ela também verifica limites de objetos e restrições de hierarquia e física. Para agrupar instâncias, desvincule primeiro os prefabs filhos. O formato aceita uma raiz por modelo, 64 níveis, até 4.096 objetos por prefab e 8.192 por cena.
- Cada transação confirmada corresponde a uma ação de desfazer no editor. Cancelar ou encontrar uma incompatibilidade deixa o documento original intacto.

## Verificação reproduzível

No Windows, após compilar o pacote nativo com `npm.cmd run native`, execute `node tests/windows-authoring.mjs` no diretório da Somnium. O teste cria um projeto temporário em `build`, grava e reabre um arquivo `.somnium`, compara os 11 canais com o núcleo C++, verifica a simulação, a renderização pelo WARP e a edição de uma cópia da cena. Também cobre instâncias em mais de uma cena, variantes, referências, alterações locais, projetos antigos e tentativas de remover objetos ainda usados. O comando imprime o caminho da captura do editor de animação.
