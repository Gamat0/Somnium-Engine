# Identidade visual

Duas curvas de lua crescente desenham o S de Somnium. No espaço superior, uma estrela de quatro pontas retoma o ponto de luz da primeira marca. O nome tem letras geométricas desenhadas em curvas vetoriais. A marca funciona sem fontes instaladas. A interface usa Inter, incluída no aplicativo.

Na capa do Hub, o Viajante de **Rota das Estrelas** observa a lua sobre o lago. A arte do guia é uma ilustração original. As miniaturas dos jogos mostram os próprios exemplos e as dos projetos podem mostrar a última cena salva. O fundo grafite e os ícones em tons de cinza deixam as cores das cenas em evidência.

## Usar a marca

Use a composição horizontal na abertura de uma apresentação, a vertical em capas estreitas e o símbolo isolado nos botões. Reserve em volta do conjunto uma margem de pelo menos um quarto da altura do símbolo. Em espaços com menos de 144 pixels de largura, prefira o símbolo sozinho.

Sobre fundo escuro, a estrela e o nome usam branco `#FAFAF6`. O S vai de turquesa `#5CFCF5` a violeta `#747CFF`, e a palavra ENGINE usa azul `#58ACFF`. A versão para fundo claro escurece o degradê e troca as letras e a estrela por azul-noite `#0B1021`. As versões de uma cor atendem à impressão em tinta única.

No terminal, na pasta do código-fonte com as dependências instaladas, execute `npm.cmd run brand`. Abra `release/Identidade-Somnium/Guia.html` para comparar composições e exportar SVG ou PNG. As pastas Logo e Simbolo têm fundo transparente. A pasta Icones inclui o ícone do Windows. A montagem das variantes fica em `art/signature.mjs`.

## Paleta e controles

Em `editor/base.css`, altere as variáveis do seletor `:root` para ajustar os elementos compartilhados pelo Hub e pelo editor.

| Variável | Cor | Uso |
| --- | --- | --- |
| `--bg` | `#15171b` | Fundo da biblioteca |
| `--panel` | `#1d2025` | Painéis e janelas |
| `--sub` | `#272a31` | Controles secundários |
| `--line` | `#353940` | Divisórias |
| `--white` | `#f2f4f8` | Títulos e texto principal |
| `--muted` | `#9fa8b5` | Metadados |
| `--main` | `#75caff` | Ação principal e links |
| `--chosen` | `#213d55` | Fundo de uma seleção |
| `--gold` | `#ffd07d` | Estrela de favorito |

A área de criação usa variáveis locais em `editor/studio.css`. Você pode ajustar esses tons sem recolorir a biblioteca do Hub.

| Variável | Cor | Uso |
| --- | --- | --- |
| `--sn-surface` | `#383b40` | Fundo dos painéis |
| `--sn-head` | `#44484e` | Cabeçalhos |
| `--sn-input` | `#26292d` | Campos de entrada |
| `--sn-line` | `#212327` | Separadores |
| `--sn-accent` | `#69aff0` | Realces e foco |
| `--sn-active` | `#355d84` | Linha ou controle ativo |

Para ajustar o tamanho e a disposição desses elementos, veja [Modificar o editor](Paineis.md).

Uma seleção também deve ser identificável pelo contorno, pela marca de seleção ou pelo preenchimento de um ícone. Teste a navegação com Tab e confira se o foco continua visível sobre imagens.

## Trocar uma peça por vez

- `art/mark.svg` contém o símbolo em uma área de 400 × 400. A versão `art/mark-small.svg` reforça os contornos e a estrela para a barra do editor e os ícones de 16 a 24 pixels. Mantenha as duas variações em sincronia.
- `art/wordmark.svg` e `art/engine.svg` contêm as letras do nome e da linha inferior. Preserve os respectivos atributos `viewBox`.
- Depois de editar os vetores, execute `npm.cmd run build` e `npm.cmd run native`. A primeira etapa atualiza a interface e gera um ICO em dez resoluções. A segunda incorpora o ícone aos executáveis. Para renovar o pacote da marca, execute `npm.cmd run brand`.
- `art/horizon.mjs` desenha a ilustração em 2200 × 700. Para mudar a posição da lua, altere as coordenadas em `sky()`. A função `traveler()` desenha o personagem. Reserve a parte esquerda para o texto.
- `art/identity.mjs` gera `build/art/identity.png` durante a compilação. Edite o desenho de origem para que a próxima compilação preserve suas mudanças.
- `art/scene-2d.svg` e `art/scene-3d.svg` ilustram as cenas vazias. Em `editor/hub-models.tsx`, o mapa `art` associa cada modelo à miniatura correspondente.
- `editor/hub.css` controla os recortes da ilustração em `.welcome-art` e `.resume`. O editor usa `editor/studio.css`, o manual usa `editor/guide.css` e a interface dos jogos usa `player/game.css`.

## Usar uma imagem particular

Por padrão, o Hub usa a paisagem vetorial mesmo quando existe um arquivo `art/brand/SOMNIUM.png`. Para testar outra capa, coloque uma cópia PNG nessa pasta com esse nome. A faixa se adapta à largura da janela e recorta a imagem pelo centro. Confira o resultado em mais de uma resolução.

No PowerShell, abra um terminal na raiz da Somnium e execute o bloco a seguir. A variável vale apenas para a compilação indicada.

```powershell
$env:SOMNIUM_BRAND = '1'
try {
    npm.cmd run build
} finally {
    Remove-Item Env:SOMNIUM_BRAND
}
```

Abra `dist/index.html` para conferir o resultado. A imagem particular fica incorporada ao HTML do Hub. O aviso correspondente aparece em `dist/Licencas.txt`. O Git e o pacote de fontes ignoram o PNG local. Os jogos exportados ficam independentes dessa imagem.

Para restaurar a paisagem original, execute `npm.cmd run build` no mesmo terminal, depois do bloco acima. A variável `SOMNIUM_PUBLIC=1` também força a arte livre e tem prioridade sobre `SOMNIUM_BRAND=1`. Antes de distribuir, confirme que a compilação terminou com sucesso e confira as licenças dos materiais incluídos.

## Conferir o resultado

Após a compilação, `node tests/visual.mjs` registra o Hub, a janela de criação, os modelos e o editor em `reports`. Use `node tests/hub.mjs` para conferir a biblioteca, os filtros e o fluxo de criação em janelas de tamanhos diferentes.
