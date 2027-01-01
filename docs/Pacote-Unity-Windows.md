# Pacotes locais da Unity no Windows

A Somnium abre arquivos `.unitypackage` diretamente no editor Windows. Use um pacote exportado de um projeto seu ou com autorização para converter os recursos. A operação lê o arquivo em memória e prepara cópias editáveis. O arquivo original permanece intacto.

## Como importar

1. Abra o projeto de destino na Somnium e pare a partida.
2. Escolha **Recursos → Importar da Unity**. Selecione o pacote na unidade local. Também é possível usar **Recursos → Importar arquivo** ou arrastar o pacote para a janela do projeto aberto.
3. Confira as cenas, os prefabs, os materiais, o código e os recursos avulsos na lista. A prévia mostra a cena ou o material em Direct3D 12, as dimensões das imagens, os dados da malha e os parâmetros de áudio. Não há reprodução automática de som.
4. Leia **Relatório da conversão**. Se faltar uma dependência, use **Adicionar arquivos** para incluir outro pacote ou os originais compatíveis. Os arquivos soltos precisam manter os respectivos `.meta` ao lado para recuperar os vínculos.
5. Para trocar a cena inicial, selecione a cena e marque **Definir a cena como inicial**. Clique em **Importar tudo** para confirmar o lote. **Cancelar** preserva o projeto atual.
6. Confira o resultado no Inspetor e salve o projeto. **Ctrl + Z** desfaz a importação inteira no editor de cena.

Um pacote pode conter somente recursos avulsos. Por exemplo, um PNG e um modelo OBJ entram nas respectivas pastas de recursos mesmo sem uma cena. Se duas cópias do mesmo conteúdo tiverem GUIDs diferentes, a Somnium reutiliza o recurso equivalente. As pastas originais do pacote servem para identificar arquivos e não são recriadas no computador.

## Conteúdo e referências

| Origem dentro do pacote | Tratamento |
| --- | --- |
| `.unity`, `.prefab`, `.mat` e perfis `.asset` serializados em texto | Seguem o [conversor de cenas, prefabs e materiais](Importar-da-Unity-Windows.md). Documentos binários são omitidos com aviso. |
| `.shadergraph` | Aproveita propriedades e conexões diretas reconhecidas. Veja os [limites do conversor de materiais](Pipelines-Unity-Windows.md). |
| `.cs` em UTF-8 | O Roslyn adapta o subconjunto compatível e verifica a compilação. A prévia mostra a cópia convertida. A importação não inicia o jogo nem executa os componentes. Revise o código antes de jogar. |
| `.png`, `.jpg`, `.jpeg`, `.webp` | O decodificador de imagens verifica os dados. As referências de materiais e sprites usam o GUID do recurso. |
| `.glb`, `.obj` e `.fbx` | Aplicam-se as limitações dos conversores de modelos da Somnium. Os recursos devem acompanhar o arquivo. O leitor de OBJ ignora as bibliotecas de material externas. |
| `.wav` PCM | Clipe mono ou estéreo de 8 a 192 kHz. O recurso avulso pode ser associado a uma fonte de som no Inspetor. |
| Outros formatos, incluindo `.dll`, `.shader` e `.gltf` | O relatório identifica as omissões. Para glTF, prefira um GLB com recursos incorporados. |

O pacote precisa trazer as dependências desejadas. A Somnium não procura arquivos citados no conteúdo em outras pastas e não acessa endereços da rede. O caminho `Assets/...` é um identificador interno. Um material solto pode usar uma imagem de um pacote no mesmo lote e vice-versa. Evite selecionar novamente arquivos já presentes no pacote, pois GUIDs repetidos tornam a associação ambígua.

## Formato e limites

O leitor espera um tar comprimido com gzip como o exportado pela Unity. Cada grupo é identificado por 32 dígitos hexadecimais e contém `pathname`, `asset.meta` e `asset` em qualquer ordem. A entrada de pasta identificada por `folderAsset: yes` pode omitir `asset`. O GUID do arquivo de metadados precisa coincidir com o do grupo.

| Limite | Valor |
| --- | --- |
| Seleção inicial e lote combinado | Até 128 arquivos selecionados e até 128 documentos ou recursos compatíveis depois de abrir os pacotes |
| Volume | Até 64 MiB de pacotes comprimidos e até 64 MiB de dados descompactados no lote, incluindo cabeçalhos tar e arquivos soltos |
| Cada arquivo | Até 32 MiB, aplicando-se também os limites específicos de cada conversor |
| Estrutura por pacote | Até 512 grupos e 2.048 entradas tar |
| Metadados e caminhos | Até 256 KiB por `asset.meta` e 4.096 bytes por `pathname`, limitado a 1.024 unidades UTF-16 e 64 segmentos depois da leitura |
| Projeto resultante | Até 96 MiB de JSON em UTF-8 |

O leitor recusa links, caminhos absolutos, segmentos `..`, nomes reservados do Windows, arquivos duplicados no mesmo caminho, cabeçalhos corrompidos, tamanho inconsistente e referências externas em GLB. O suporte cobre arquivos regulares e pastas do tar básico. Extensões tar para substituir caminhos e arquivos especiais ficam fora deste formato. Se a leitura ou a validação falhar, corrija o pacote de origem e tente novamente.

## Teste local

Na raiz da Somnium, com o SDK privado e o runtime do Windows compilados, execute em PowerShell.

```powershell
node tests/unity-package.mjs
```

O teste usa arquivos de exemplo próprios em uma pasta isolada de `build`. Verifica a leitura dos grupos fora de ordem, a prévia de recursos avulsos, a combinação de pacote e arquivo solto, a conversão C# sem executar o código, os limites e a recusa de arquivos adulterados.

Para revisar uma cena no editor, siga o roteiro de [Observatório e Vagalumes](Importar-da-Unity-Windows.md#experimente-com-o-material-incluído). Confira as instâncias do prefab Farol e a referência de Planeta para Praça.
