# Seu primeiro jogo na Somnium

Em dez minutos, você pode modificar um jogo de plataformas, testar uma mudança de física e entregar uma cópia a outra pessoa.

## 1. Abra o Hub

No Windows, abra **Somnium.Hub.exe** ou **Somnium.exe** na pasta do aplicativo. Mantenha os arquivos da pasta juntos. Em **Modelos**, clique em **Rota das Estrelas**, dê o nome **Meu primeiro salto** e confirme. O editor abre em outra janela. O Hub continua disponível e você pode fechá-lo sem interromper a edição.

Na edição Web, abra o `index.html` do pacote Web no navegador. Escolha **Rota das Estrelas** em **Modelos**, digite o mesmo nome e clique em **Criar projeto**. O navegador mantém uma biblioteca separada e abre o editor na mesma aba. Nas duas edições, o modelo original continua disponível.

## 2. Faça uma previsão

No painel Hierarquia, clique em **Viajante**. No Inspetor, em **Controle do jogador**, veja o valor de Salto. O valor inicial é 10 unidades por segundo. Você acha que o viajante chega à segunda plataforma se o impulso cair para 6?

1. Clique em **Jogar** na barra superior ou pressione F5.
2. Caminhe com A e D ou as setas. Use Espaço para saltar e pegue as três estrelas.
3. Pressione P para pausar. O botão ao lado da pausa avança um passo de 1/60 de segundo. Use Esc para liberar o mouse e F5 para sair da partida.
4. Mude Salto para 6. Repita o primeiro salto. Ele fica baixo demais para vencer o desnível.
5. Clique na cena e pressione Ctrl + Z para restaurar 10. Experimente 11 e compare.

O jogo sempre começa com uma cópia da cena. Pegar uma estrela durante o teste preserva a estrela da cena editável.

## 3. Mude o objetivo

Selecione **Estrela 1** e use Ctrl + D. Mova a cópia usando as setas coloridas da ferramenta Mover. Coloque-a sobre a plataforma inicial, um pouco à direita do viajante. Dê o nome **Estrela extra**.

Em Viajante, abra **Eventos** e mude a condição Pontos de 3 para 4. Ajuste também a mensagem de vitória e o texto do objeto Painel para `★  {score} / 4`. Teste, salve com Ctrl + S e reabra pelo Hub.

## 4. Veja o que o código controla

No Inspetor do Viajante, procure **LimiteDeQueda (C#)**. O campo Altura tem o valor −5,8. Clique em **LimiteDeQueda.cs**. A cada passo, o componente compara a altura do personagem com esse limite e pede o reinício da partida se necessário.

Mude **Altura** para −2,5 no Inspetor, entre no jogo e ande para a direita sem pular. Compare o tempo até o reinício. Restaure −5,8 ao terminar. Experimente também desmarcar **Ativar SomDoSalto**. O personagem ainda salta. O outro componente controla apenas o som.

Para escrever seu próprio comportamento, abra o capítulo [Scripts em C#](CSharp.md). Para conhecer os painéis e atalhos, consulte [Área de trabalho](Area-de-trabalho.md).

## 5. Entregue o jogo

Clique em **Verificar** na barra inferior. Abra **Exportar** e escolha **Web · HTML offline**. Abra o arquivo index.html de saída, mesmo sem conexão. Com **Windows x64**, compartilhe a pasta inteira e abra Jogar.exe. Com **Projeto editável**, você leva a fonte para outro Hub.

## Onde ficam os arquivos

O aplicativo usa a pasta Documentos definida no Windows. Dentro de Somnium, Projetos recebe os arquivos .somnium, Backups guarda versões anteriores e Exportados recebe cada saída em uma pasta separada. Para recuperar uma versão, use **Arquivo → Recuperar versão** no editor. Escolha a cópia e salve com outro nome.

A edição Web usa IndexedDB no perfil e endereço atuais. Antes de limpar os dados ou mudar de máquina, exporte um projeto editável. As opções do cartão permitem recuperar uma cópia da gravação anterior.

## Como continuar

O capítulo Editor e componentes explica o mapa de blocos e os atalhos. Em [Exemplos jogáveis](Exemplos.md), escolha outro projeto conforme o que quer aprender. Para alterar a própria Somnium, siga o caminho de uma mudança em [Por dentro da engine](Arquitetura.md) e use [Compilar e modificar](Compilacao.md) para gerar a sua versão.
