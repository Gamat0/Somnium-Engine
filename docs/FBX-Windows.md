# FBX e o Hangar do Lume

Abra **Tutoriais → Abrir projeto / Hangar do Lume** ou inicie `Somnium.exe --lume`. O robô usa uma malha animada feita para a Somnium e dois clipes de três segundos. Pressione F5 para jogar.

| Tecla | O que acontece |
| --- | --- |
| A e D | O Lume gira em torno do eixo vertical |
| W e S | O robô sobe e desce sobre a base |
| Espaço | O braço acena e volta ao voo |
| R | O robô volta à pose e posição de partida |

Saia com Esc. Selecione **Lume** na Hierarquia. No componente `Piloto`, aumente o valor de `mistura` de 0,32 para 0,8 segundo e repita o gesto. Veja em `Piloto.cs` como `CrossFadeInFixedTime` mistura os clipes `VOAR` e `ACENAR`. O script usa `GetCurrentAnimatorStateInfo(0).normalizedTime` para começar a volta quando o gesto chega a 88% do ciclo. Edite a cópia e salve o próprio projeto com Ctrl + S.

## Trazer um modelo

1. No Windows, use **Recursos → Importar arquivo…** e selecione o FBX. O arquivo original fica no disco. Uma cópia convertida para GLB entra no projeto e acompanha as exportações para Windows e Web.
2. Na janela de Projeto, abra **Prévia e referências…** no modelo. Confira o tamanho, as cores, as normais e os clipes em **Animar**. Verifique a escala perto de um cubo de uma unidade.
3. Crie um objeto com o modelo. No Inspetor, abra **Malha → Clipe**. A busca mostra o nome e a duração de cada animação. A escolha fica no campo `clip` e pode ser desfeita. A opção Automático usa o primeiro clipe. Em uma seleção múltipla, a troca afeta as instâncias que usam o mesmo arquivo. Para usar um componente C# como `Piloto`, mantenha o controlador de estados desativado nesse objeto.
4. Use `GetComponent<Animator>()` e `HasState("VOAR")` antes de iniciar a animação. Se dois clipes tiverem o mesmo nome, escolha o índice com `Play("#0")` ou `Play("#1")`. Cada objeto tem seu próprio relógio. Veja também [Animator em C#](Animator-CSharp-Windows.md) e [modelos GLB animados](Animacao-GLB-Windows.md).

## O que é convertido

O importador usa a face frontal por padrão e preserva materiais que declaram duas faces. Modelos GLB já incorporados conservam a configuração original. Para mudar apenas uma instância, escolha **Faces visíveis** na malha. Volte a **Automáticas** para seguir os materiais do arquivo.

O leitor C++ usa [ufbx 0.25.0](https://github.com/ufbx/ufbx/tree/v0.25.0). Aceita FBX binário e ASCII, ajusta as unidades para metros e usa Y para cima. Triangula as faces e converte a hierarquia, as posições, as normais, um conjunto de UV e as divisões por material. O material pode incluir cor de base, opacidade, emissão, metal e rugosidade. Para mapas de base, normal e emissão, incorpore imagens PNG ou JPEG no FBX. O leitor trabalha em memória e ignora caminhos externos.

A conversão admite um esqueleto por malha, com até quatro influências de ossos por vértice. Os clipes passam a trilhas de translação, rotação e escala com interpolação linear. Revise a pose de repouso e as curvas no editor. Para deformações por morph targets prefira um GLB com os alvos incorporados. O fluxo FBX não recria grafos de materiais, câmeras, restrições de rig ou configurações de personagem humanoide. Também não escreve novos FBX.

A origem e o GLB resultante devem ter no máximo 32 MiB cada. O conversor admite até 8.192 nós, 4.096 materiais e 64 clipes de até uma hora cada, dentro dos limites de memória. Divida arquivos muito grandes em modelos menores. O conversor e a licença de ufbx acompanham o editor. O jogo exportado usa o GLB já incluído.

## Recriar e conferir os modelos

Os arquivos `Guia.fbx`, `Guia.glb` e `Braco.fbx` ficam em `art/guide` no código-fonte e em **Modelos** no pacote de exemplos. O segundo FBX mostra dois ossos deformando uma malha. O script original `art/guide/Guia.py` permite modificar as peças, os materiais e os movimentos no Blender. Use uma pasta de saída nova.

```powershell
blender --background --factory-startup --python-exit-code 1 --python art/guide/Guia.py -- build/novo-guia --no-render
```

Depois de `npm.cmd run native`, execute `node tests/windows-fbx.mjs`. A prova inclui um quadrilátero em ASCII e os dois FBX binários. Ela compara a posição dos vértices calculada pelos leitores do Windows e da Web, inclusive no meio da transição, e grava capturas da GPU e do adaptador WARP em uma pasta temporária dentro de `build`.
