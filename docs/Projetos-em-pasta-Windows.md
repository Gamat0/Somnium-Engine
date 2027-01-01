# Trabalhar em pasta e criar modelos

Há duas formas de guardar o mesmo projeto. Use um arquivo `.somnium` para enviar uma cópia editável a alguém. Salve em pasta para ver em um comparador de texto quais cenas, scripts e materiais mudaram entre duas versões.

## Do Hub à primeira alteração

1. Abra uma cópia de Prisma, escolha **Arquivo → Salvar em pasta** e selecione a pasta que vai conter o projeto. O editor cria uma subpasta com o nome do jogo. Se já existir, acrescenta um número.
2. Use **Arquivo → Mostrar no Explorador**. Abra um dos arquivos de `Assets/Scripts` na IDE. Mude o valor de uma constante ou acrescente um comentário e salve.
3. Volte ao editor. O Console avisa sobre mudanças externas. Escolha **Arquivo → Recarregar pasta**. A Somnium lê o índice, verifica os arquivos e tenta manter a seleção. Ctrl + Z restaura o estado anterior em memória.
4. Verifique o código em **Ferramentas → Scripts C#** e pressione F5. Um arquivo alterado em outro programa só entra na sessão após o recarregamento.
5. Pressione Ctrl + S para gravar no mesmo formato. Para voltar ao arquivo portátil, use **Ctrl + Shift + S** e escolha um novo `.somnium`. Para continuar em pasta mais tarde, abra `Projeto.somnium.json` com Ctrl + O ou arraste a pasta para o editor. Se o projeto estiver aberto, as duas opções ativam a mesma janela.

## O que versionar

Inclua o índice `Projeto.somnium.json` e o diretório `Assets` no repositório. O índice associa cada identificador a um caminho relativo e conserva os ajustes gerais. Use o editor para criar e excluir itens. Copiar um novo arquivo por fora não o registra no índice.

| Caminho em Assets | Conteúdo |
| --- | --- |
| Scenes | Uma cena por arquivo .scene.json |
| Materials | Materiais em .mat.json |
| Prefabs | Definições em .prefab.json |
| Scripts | Componentes C# do jogo |
| Editor | Comandos C# de autoria |
| Textures, Models, Audio | Imagens, modelos e sons |

Depois de integrar alterações pelo Git, confira os identificadores nas referências e recarregue a pasta. Não há mesclagem automática de conflitos. Se o índice passar a representar outro projeto, abra-o novamente. Evite apontar duas cópias do editor para a mesma pasta durante a gravação.

O salvamento confere os arquivos registrados pelo conteúdo, escreve as mudanças em temporários e tenta reverter as trocas se alguma falhar. Um arquivo externo ocupando o caminho de um novo recurso impede a gravação. Em caso de conflito, salve uma cópia em outro local antes de recarregar. Os backups da versão anterior ficam em Documentos/Somnium/Backups. Os limites são 192 MiB para a soma dos arquivos de autoria e 96 MiB para o projeto reconstruído. Os arquivos de mídia podem crescer na conversão para texto.

## Verificar pelo terminal

Com as dependências instaladas e o build da Somnium pronto, execute os comandos a partir da pasta que contém package.json. Substitua a pasta de exemplo pelo caminho do seu projeto. Para o último comando, gere também o pacote Windows com `npm.cmd run native`.

```powershell
npm.cmd run somnium -- verificar "D:\Jogos\Prisma"
npm.cmd run somnium -- empacotar "D:\Jogos\Prisma" "Prisma-editavel.somnium"
npm.cmd run somnium -- web "D:\Jogos\Prisma" "Prisma.html"
npm.cmd run somnium -- windows "D:\Jogos\Prisma" "Prisma-Windows"
```

## Um modelo para a equipe

1. Defina a cena inicial e enquadre a câmera do jogo. Selecione **Arquivo → Salvar como modelo** e dê um nome à variação.
2. Abra **Meus modelos** no Hub. O cartão usa uma captura de 640 × 360 da cena inicial. Cada criação a partir do cartão recebe uma identidade independente.
3. Use **Ver pasta** para localizar `Modelo.somnium`, `Modelo.json` e `Capa.jpg` em Documentos/Somnium/Modelos. Para compartilhar a base editável, envie `Modelo.somnium`. No outro computador, abra **Meus modelos → Importar** e escolha a cópia.

O modelo inclui os scripts e os recursos. Confira as licenças e remova informações privadas antes de compartilhar. Para distribuir apenas uma seleção de itens, consulte o capítulo de pacotes.
