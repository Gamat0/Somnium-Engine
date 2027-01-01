# Modo de prefab no Windows

Abra a pasta **Prefabs** no painel Projeto, clique com o botão direito em um recurso e escolha **Abrir no modo de prefab**. Para abrir a partir de uma instância, selecione a raiz ou um filho e escolha **Prefabs → Editar prefab isoladamente**. **Ferramentas → Prefabs → Abrir prefab** também permite escolher uma definição sem procurar uma instância.

A janela mostra a definição que serve de modelo para novas instâncias. As alterações locais feitas numa cópia da cena ficam fora desta edição. O número de instâncias indicado no topo inclui todas as cenas do projeto.

## Editar sem alterar as cenas

1. No painel **Hierarquia**, selecione a raiz e use **+ Filho**. Escolha um objeto vazio ou uma forma. Modelos 3D ficam disponíveis quando o projeto contém um GLB.
2. Em **Objeto**, altere nome, tag, estado ativo, posição, rotação e escala. As coordenadas de cada filho são locais ao pai.
3. Em **Aparência**, escolha uma malha e atribua um material do projeto. Escolher **Local** mantém uma cópia dos valores da superfície no objeto. Para alterar todas as cópias vinculadas de um material, abra o editor de materiais no projeto.
4. Use **Ações** para editar [animações](Animacao-e-Prefabs-Windows.md), [controladores de estados](Controlador-de-Animacao-Windows.md), [regras](Regras-Windows.md) e [lógica visual](Logica-Visual-Windows.md). Aplicar dentro dessas janelas devolve a alteração à cópia temporária.
5. **Aplicar prefab** valida a nova definição e a substitui no projeto aberto. **Cancelar** descarta a cópia temporária. A câmera de trabalho, a grade e a iluminação auxiliar nunca são gravadas no prefab.
6. Salve o projeto no editor principal. Ao instanciar o modelo, os novos objetos usam a definição atualizada. Para levar a mudança às cópias que já estão nas cenas, revise as diferenças e use **Atualizar todas as instâncias** em uma operação separada.

Uma atualização conserva nome, posição, bloqueio, pai e as coordenadas de interface da raiz de cada instância. Alterações nos filhos e ajustes locais de outros componentes podem ser substituídos. Consulte [as regras de propagação e desvinculação](Animacao-e-Prefabs-Windows.md#o-que-permanece-local).

## Hierarquia e transformações

- Digite no campo **Buscar** para filtrar por nome ou tag. Os pais dos resultados continuam visíveis.
- Arraste um objeto sobre outro na hierarquia ou escolha o destino em **Pai**. **Preservar mundo** recalcula a pose local para conservar a aparência global. Desmarque a opção para manter os valores locais.
- A troca de pai é recusada se criar um ciclo, ultrapassar a profundidade do modelo ou exigir uma transformação que inclua cisalhamento. Um pai com escala nula impede a conversão para o espaço local.
- Use **↑** e **↓** para reordenar irmãos. **Duplicar** copia a ramificação inteira. **Excluir** remove o ramo, desde que os objetos restantes não apontem para ele.
- Uma definição tem uma raiz única e admite até 4.096 objetos com profundidade máxima de 64. Instâncias aninhadas precisam ser desvinculadas antes da captura.

| Comando | Ação |
| --- | --- |
| W, E, R | Mover, girar ou mudar a escala |
| Arrastar a alça colorida | Editar o eixo X, Y ou Z |
| Arrastar o centro ou a malha | Mover no plano da câmera, girar no eixo principal ou aplicar escala uniforme |
| Ctrl durante o arraste ou **Ajuste** | Encaixar em intervalos de 0,25 unidade, 15 graus ou 0,1 de escala |
| Esc durante o arraste | Cancelar o gesto em andamento |
| Botão direito, botão central e roda | Orbitar em 3D, deslocar a câmera e ajustar a distância |
| F ou clique duplo | Enquadrar a ramificação selecionada |
| Home | Enquadrar o modelo inteiro |
| Ctrl + F | Buscar um objeto |
| Insert, Ctrl + D, Delete | Criar um filho, duplicar ou excluir o ramo |
| Ctrl + Z, Ctrl + Y | Desfazer ou refazer dentro da janela |
| Ctrl + S | Aplicar o prefab ao projeto aberto |

Para mover um elemento da interface do jogo, deixe **UI** ligada e arraste o elemento diretamente na prévia. As coordenadas são percentuais e indicam o centro do elemento. Desative **UI** para selecionar uma malha que esteja atrás dele. A opção **2D** alterna a projeção da câmera de trabalho.

**Objeto → Camada** usa as 16 camadas de renderização do projeto. Para uma câmera, abra **Aparência → Camadas visíveis**, marque os grupos desejados e confira **Testar na prévia**. O teste mantém a posição da câmera de trabalho e aplica somente a máscara de visibilidade. A máscara de colisão do corpo físico é independente.

## Componentes e referências

A janela edita malhas, materiais, luzes, câmeras, interface, som e propriedades básicas do corpo físico na raiz. O painel **Ações** permite ativar ou desativar componentes C# já associados. Abra **Campos** para editar valores numéricos, opções, texto, cores, vetores e referências `GameObject` quando os metadados estiverem disponíveis. **Restaurar valores do script** remove os valores personalizados dos campos conhecidos. Nenhum inicializador de script é executado nessa leitura.

As referências internas usam identificadores persistentes. Uma cópia da ramificação remapeia alvos internos e conserva os demais vínculos locais ao prefab. Campos comuns de texto preservam seu conteúdo, inclusive quando ele coincide com o identificador de um objeto. Se os metadados C# necessários estiverem indisponíveis, a operação de remapeamento é recusada. Compile os scripts no editor principal para disponibilizar essas informações.

A janela de trabalho mostra a geometria em Direct3D 12. O jogo completo continua disponível no editor principal. Para testar uma regra ou um fluxo, a ferramenta cria uma cena provisória com o prefab e uma câmera própria. O teste ocorre numa cópia sem scripts de usuário. Use uma instância na cena para ajustar terreno, mapa de blocos, partículas, controles de personagem e outros parâmetros especializados. A opção **Aplicar ao prefab** incorpora essas alterações ao modelo depois da revisão.

## Histórico e testes

Cada arraste concluído gera uma alteração. O histórico local comporta até 64 operações, com descarte das mais antigas conforme o tamanho dos dados. A confirmação final entra no histórico do editor principal como uma única alteração. Se a validação falhar, o documento original fica intacto e a cópia permanece disponível para correção.

Depois do build nativo, execute `node tests/windows-authoring.mjs --prefab-only`. O teste monta um farol com 21 objetos, duas instâncias e referências C#. Verifica hierarquia, preservação de pose, campos de script, erros de validação, referências de regras e lógica, histórico, cancelamento, gravação, reabertura e propagação explícita. A etapa visual usa o Direct3D 12 com WARP e grava `PrefabStage.png` e `PrefabStagePose.png` na pasta de testes indicada pelo comando.
