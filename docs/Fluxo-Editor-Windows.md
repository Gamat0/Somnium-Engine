# Testar uma cena no editor Windows

Use este roteiro para conferir uma cena desde a seleção de um objeto até o primeiro teste com a câmera do jogo. Salve o projeto antes de iniciar a partida para poder comparar o resultado com a cena editada.

## Do objeto ao teste

1. Selecione um filho na Hierarquia e confira o realce, o contorno e os eixos na Cena. Clique em outro objeto na Cena para revelar o caminho dele na Hierarquia. Clique no espaço vazio para limpar. O Inspetor fixado mantém o alvo até você soltar o cadeado. Clique no nome da cena para editar ambiente e gravidade.
2. No Inspetor, edite nome, ativação, etiqueta, camada e transformação. Use a seta de uma seção para recolhê-la. Para mudar o pai, arraste o filho na Hierarquia. Confira o resultado com Ctrl+Z e Ctrl+Y. Salve com Ctrl+S e reabra o projeto.
3. Na árvore do Projeto, abra Scripts ou use a busca. Arraste um C# de componente compatível até o Inspetor. Leia o destino antes de soltar. A seleção múltipla recebe o componente em conjunto. Se o Inspetor estiver fixado, o alvo é o objeto fixado. Dependências entram na mesma operação de desfazer.
4. Edite um campo serializado reconhecido, por exemplo `public float sensibilidade = 2f;`. Salve o projeto. Abra o script no editor externo integrado, altere o inicializador e salve. Volte à Somnium e aguarde o diagnóstico. O valor já definido no objeto deve continuar igual. A integração usa os arquivos da área de código do projeto e faz uma segunda leitura ao voltar ao editor. Não há vigilância contínua de pastas arbitrárias.
5. Use F5 para jogar com a câmera da partida. Esc libera o mouse. Ctrl+Shift+P pausa ou continua. Ctrl+Alt+P avança um quadro em pausa. F5 para e volta à Cena. A posição de edição é independente e as alterações temporárias do jogo ficam na sessão. Se um painel estiver ampliado, restaure-o com Shift+Espaço.
6. No Console, filtre por texto ou severidade e agrupe repetições. Selecione o registro para ler detalhes. Diagnósticos de compilação podem trazer arquivo e linha. A origem e a pilha dependem dos dados fornecidos pela execução. Mensagens simples podem não ter pilha.
7. Arraste as divisórias para redimensionar painéis. O X do grupo inferior fecha a aba ativa. Ao fechar a última, a área acima cresce. Use o menu Janela para reabrir Projeto ou Console. A vista secundária pode ser recolhida. O editor mantém uma vista principal. A organização livre de janelas da Unity não foi reproduzida.

## Alcance

A prévia mantém o compilador, os campos e o sistema de entrada da Somnium. A compatibilidade com C# e com APIs da Unity é parcial. Esta etapa se concentra no editor Windows. O editor Web tem seu próprio gerenciamento de painéis. Consulte também [Scripts](Scripts-Windows.md) e [Vista Jogo](Vista-Jogo-Windows.md).
