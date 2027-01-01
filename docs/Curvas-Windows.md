# Curvas Bézier 3D no Windows

Abra a ferramenta **Curvas** para desenhar caminhos, gerar estradas, tubos e fitas ou animar um objeto. A janela usa C# e Direct3D 12. O projeto recebe um GLB com os parâmetros da curva e, conforme o destino escolhido, objetos ou um clipe de animação nativo. A malha e o clipe funcionam no Windows e na Web.

## Desenhar uma pista

1. Em **Pontos**, escolha **Circuito** e clique em **Usar traçado**. Para desenhar à mão livre, pressione **D**, arraste no plano e solte perto do início para fechar o circuito. **Ctrl+Z** desfaz o traçado inteiro.
2. Pressione **W** e arraste os círculos numerados. Arraste o losango de entrada ou de saída para ajustar a tangente. As setas coloridas permitem restringir o movimento a X, Y ou Z.
3. Clique duas vezes na linha para dividir um trecho sem mudar sua forma. Use **Largura local** para alargar uma curva e **Inclinação em graus** para elevar um dos lados da pista.
4. Em **Perfil**, escolha **Estrada**. Ajuste a largura, a espessura e as faixas. **Orientação** exibe os eixos transversais do perfil ao longo do caminho.
5. Use **Reproduzir** ou arraste o controle inferior para percorrer a curva. Pressione **P** para examinar a geometria sem as alças.
6. Informe o nome, selecione **Criar malha e novo objeto na cena** e clique em **Aplicar**. Salve o projeto para gravá-lo em disco.

Para continuar a edição, selecione o modelo da biblioteca ou o objeto que usa a malha e abra **Curvas** novamente. Também é possível usar **Exportar GLB** e **Abrir GLB…** para trabalhar com uma cópia independente do projeto.

## Tangentes

O ponto usa coordenadas locais. Os vetores de entrada e saída são relativos ao ponto. Cada trecho cúbico vai de um ponto até o seguinte, passando sob a influência da alça de saída do primeiro e da alça de entrada do segundo.

| Modo | Efeito |
| --- | --- |
| Automáticas | A direção e o comprimento acompanham os pontos vizinhos |
| Lineares | As alças apontam para os vizinhos, a um terço da distância. Com ambas as extremidades lineares, o segmento fica reto |
| Espelhadas | As duas alças têm sentidos opostos e o mesmo comprimento |
| Alinhadas | Os sentidos permanecem opostos e os comprimentos são independentes |
| Livres | Cada alça pode ser alterada separadamente |

Mover uma alça automática passa o ponto para o modo alinhado. Mover uma alça linear ativa o modo livre. Ao dividir um trecho, a construção de De Casteljau preserva o traçado e deixa as tangentes adjacentes livres.

## Controles

| Entrada | Ação |
| --- | --- |
| Botão direito ou Alt + esquerdo | Orbitar |
| Botão do meio ou Q | Deslocar a vista |
| Roda, F, Home | Aproximar, enquadrar a seleção, enquadrar tudo |
| Teclado numérico 1, 3, 7 | Frente, lateral e topo. Ctrl mostra o lado oposto |
| Teclado numérico 5 | Alternar projeção |
| W, A, D | Mover, adicionar por clique, traçar à mão livre |
| Shift ao começar um traçado | Estender uma curva aberta |
| Shift ao arrastar, Ctrl ao arrastar | Ajuste fino, encaixe temporário |
| G, S, P | Alternar grade, encaixe e prévia limpa |
| PgUp, PgDn | Selecionar ponto anterior e seguinte |
| Insert, Delete | Dividir trecho e remover ponto |
| Espaço | Reproduzir ou pausar a prévia |
| Esc | Cancelar o gesto ou voltar ao modo de movimento |
| Ctrl+Z, Ctrl+Y | Desfazer e refazer |
| Ctrl+O, Ctrl+Shift+S, Ctrl+Enter | Abrir GLB, exportar GLB e aplicar ao projeto |

O seletor **Plano** oferece XZ, XY, YZ e o plano da tela. Se a câmera olhar paralelamente ao plano, o arraste usa o plano da tela. Depois de digitar, pressione Enter ou clique fora do campo para confirmar o valor.

## Perfil, UV e texturas

**Estrada** inclui a superfície, laterais, base e faixas opcionais. **Tubo** oferece de 3 a 48 lados. **Fita** gera uma superfície aberta de dupla face. Estradas e tubos abertos permitem fechar as extremidades com tampas.

A coordenada U atravessa o perfil. V acompanha a distância percorrida, dividida pelo valor **Repetir a cada**. Em uma curva fechada com textura, escolha um valor que divida o comprimento total em um número inteiro de repetições para alinhar a estampa na emenda.

Escolha uma imagem da biblioteca ou um arquivo local. O GLB guarda uma cópia PNG de até 8 MiB. A cor da superfície multiplica o valor da textura. Use branco para preservar as cores da imagem.

**Nivelar** mantém o eixo transversal paralelo ao chão antes da inclinação local. Com a opção desligada, o perfil é transportado ao longo da curva, compensando a torção na emenda dos percursos fechados. Se houver cruzamentos numa curva apertada, reduza a largura ou afaste os pontos.

## Distribuir objetos e animar

Em **Percurso**, escolha um objeto e sua orientação. O eixo +Z acompanha a tangente. A opção de câmera orienta o eixo óptico −Z ao longo do caminho. **Manter a original** preserva a rotação. **Lateral** e **Altura** deslocam as cópias ou o objeto animado no referencial da curva.

As posições pertencem ao espaço local do pai do objeto. **Início no objeto** desloca o percurso para que a primeira posição calculada coincida com o objeto escolhido.

- **Distribuir cópias** cria um grupo de até 512 cópias visuais. Cada cópia herda a malha e a escala. Scripts, filhos, colisores e comportamentos permanecem no original. Nas curvas abertas, **Incluir pontas** posiciona a primeira e a última cópia nos extremos. Curvas fechadas distribuem sem duplicar a emenda.
- **Criar trajetória** grava chaves lineares de posição e, se solicitada, de rotação no componente de animação. O trajeto é amostrado por distância e inclui chaves nos pontos de controle. A confirmação de substituição aparece se já houver um clipe. As demais trilhas acompanham a nova duração. Objetos bloqueados e objetos com controlador de animação precisam ser liberados antes da aplicação.

**Prévia do objeto** usa a geometria estática de primitivas ou de um GLB compatível, com a escala do objeto. A prévia de posicionamento omite texturas e animações internas. Acima de dois milhões de triângulos distribuídos, a vista usa marcadores. A cópia no projeto preserva o componente original.

Os botões **Usar destino** apenas preparam a ação. Revise **Destino** e clique em **Aplicar** para confirmar. As cópias e as chaves geradas permanecem independentes do GLB. Alterar a curva mais tarde não reposiciona cópias antigas nem regrava automaticamente um clipe. Os parâmetros de distribuição e reprodução pertencem à sessão de edição.

## Formato e limites

O GLB usa glTF 2.0 com triângulos, normais, cores e UV. A seção opcional `meshes[0].extras.somniumSpline` conserva o perfil, os pontos, os modos, as alças, as inclinações e a largura local. Outros editores podem remover esse campo ao salvar novamente. Guarde um original para reabrir a curva inteira na Somnium.

Uma curva aberta precisa de pelo menos dois pontos e uma fechada, três. O limite é de 160 pontos e de 2 a 64 divisões por trecho. Uma malha admite até 250 mil vértices e 420 mil triângulos. Cada recurso admite 32 MiB. O clipe admite 10 mil chaves. Reduza a resolução ou os lados do tubo se atingir esses limites.

## Verificação

Com o build nativo disponível, execute `node tests/windows-splines.mjs --both`. O teste isolado exercita gestos e histórico, curvas fechadas, perfis, texturas, salvamento, reabertura, distribuição e animação. Ele compara capturas D3D12 em hardware e WARP, valida o GLB com o GLTFLoader do Three.js e confere o clipe do Windows com a execução WebAssembly.
