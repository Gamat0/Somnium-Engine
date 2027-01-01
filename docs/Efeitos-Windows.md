# Iluminação e efeitos no editor para Windows

Abra a ferramenta com o jogo parado. **Objeto** seleciona qualquer entidade da cena. Também é possível clicar numa malha na prévia. **Ativo** habilita ou desabilita o objeto inteiro, incluindo os filhos. A ferramenta protege a câmera principal e seus objetos pais contra desativação.

A janela mantém uma cópia do projeto enquanto você trabalha. As abas **Ambiente**, **Luz**, **Partículas** e **Malha** atuam nessa cópia. Use **Ver original** para comparar os resultados com o documento aberto. **Aplicar** registra todas as alterações em uma única operação de desfazer no editor principal. **Cancelar** descarta a sessão.

## Ambiente e iluminação

- Em **Ambiente**, escolha uma predefinição ou edite a cor do fundo, a luz ambiente, a intensidade e a densidade da névoa. Digite as cores em hexadecimal ou clique na amostra. A opção **Lagoa** desenha o céu com o shader da engine. A névoa continua usando a cor do fundo.
- **Sombras do projeto** vale para todas as cenas. Para ver a sombra na cena atual, use uma direcional com **Projetar sombras** e verifique as opções de sombra das malhas.
- Clique em **+ Luz** para criar um objeto independente. Para anexar uma fonte a uma entidade existente, selecione-a, abra **Luz** e use **Adicionar ao objeto selecionado**.
- Uma luz **Pontual** ilumina em todas as direções. Um **Refletor** usa o eixo Z negativo local. Ajuste a posição, a rotação em graus e o alcance.
- Com o [Skybox](Skybox-Windows.md), a rotação da luz **Direcional** controla o sol e as sombras. Escolha a fonte em **Ambiente → Sol**. Em **Automático**, vale a direcional ativa mais intensa. Cenas antigas podem usar a posição da luz em relação à origem até que você ative o Skybox. A luz **Ambiente** soma sua cor à iluminação geral.
- No Windows, até 256 luzes locais visíveis pela câmera participam do desenho, na ordem da cena. O Profiler conta as luzes pontuais e os refletores de intensidade positiva. Para economizar processamento, defina um alcance positivo que inclua apenas a área que precisa de luz. Uma fonte com alcance zero afeta a tela inteira.
- Use **Abertura (°)** de 1 a 178 para o ângulo total de um refletor. A **Penumbra** de 0 a 1 controla a fração do cone que recebe transição suave. Experimente 55° e 0,25. Para os refletores antigos, a abertura é 120° com a borda definida.

## Partículas e emissão

1. Selecione **+ Emissor** ou adicione o componente em **Partículas**. Experimente as predefinições de faíscas, brasa, neve e poeira luminosa.
2. Ajuste cores inicial e final, quantidade, tamanho, vida em segundos, dispersão, gravidade e velocidade nos eixos X, Y e Z. O shader aplica a gravidade ao Y local. Um emissor aceita de 1 a 2.000 partículas, com vida de 0,05 a 100 segundos.
3. Em **Malha**, ajuste cor, opacidade, emissão e sombras. A emissão colore a superfície. Para iluminar outras superfícies, adicione uma fonte de luz.
4. Quando houver material compartilhado, a janela oferece a opção de desvincular somente essa malha antes de editar. Sprites e textos usam a tonalidade da textura e ignoram iluminação. Os modelos GLB usam os materiais incorporados.

## Prévia

A janela usa o renderizador Direct3D 12 com os mesmos parâmetros e shaders HLSL do jogo. A prévia anima partículas e conteúdo visual dependente do tempo sem iniciar a simulação ou executar scripts. **Pausar**, **Reiniciar**, **Grade** e a visibilidade de partículas na barra da prévia não alteram o projeto.

| Operação | Controle |
| --- | --- |
| Enquadrar o objeto | F ou seletor de câmera |
| Orbitar o objeto em 3D | Arrastar com o botão direito |
| Alterar distância | Roda do mouse |
| Pausar ou continuar | Espaço |
| Desfazer ou refazer na sessão | Ctrl + Z ou Ctrl + Y |
| Aplicar a edição | Ctrl + S na janela de efeitos |

## Verificação

Após compilar a Somnium nativa, rode `node tests/windows-authoring.mjs`. A suíte testa as quatro modalidades de luz, os limites de fontes, a proteção da câmera, os materiais vinculados, os emissores, o histórico e a gravação antes de iniciar uma partida com a cópia salva. Em WARP, compara os pixels produzidos pela névoa, pela emissão, por uma luz pontual e por dois instantes de partículas. A captura da janela fica no caminho indicado pelo comando.
