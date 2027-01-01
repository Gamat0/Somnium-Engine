// SPDX-License-Identifier: MIT
// O catálogo de símbolos vem da DLL. Estas notas explicam os usos mais comuns.
const descriptions = {
  SomniumBehaviour: 'Base de componentes C# da Somnium. Anexe a classe a um objeto pelo Inspetor.',
  Component: 'Componente de um objeto da cena. Acesse o dono por gameObject e a pose por transform.',
  GameObject: 'Objeto da cena. Reúne componentes, transformação e identificação.',
  'GameObject.Find':
    'Procura um objeto por nome ou ID. Verifique o resultado antes de acessar seus componentes.',
  'GameObject.FindActive': 'Procura um objeto ativo por nome ou caminho.',
  GetComponent:
    'Procura um componente no mesmo objeto. Pode retornar nulo quando o componente não está anexado.',
  GetComponents: 'Retorna os componentes correspondentes no objeto.',
  GetComponentInChildren: 'Procura um componente no objeto e na hierarquia abaixo dele.',
  GetComponentInParent: 'Procura um componente no objeto e nos seus ancestrais.',
  TryGetComponent: 'Retorna verdadeiro quando encontra o componente e preenche o argumento de saída.',
  Instantiate: 'Cria uma instância na cena. Guarde a referência devolvida para controlar o novo objeto.',
  Destroy: 'Solicita a remoção do objeto durante a atualização da cena.',
  StartCoroutine: 'Inicia uma rotina que pode suspender a execução com yield return e retomá-la depois.',
  transform: 'Transformação do objeto. Permite consultar e alterar posição, orientação e escala.',
  gameObject: 'Objeto da cena ao qual este componente pertence.',
  Transform: 'Controla posição, orientação, escala e parentesco de um objeto.',
  'Transform.position':
    'Posição na referência usada pela Somnium. Para coordenadas mundiais explícitas use worldPosition.',
  'Transform.localPosition': 'Posição do objeto em relação ao pai.',
  'Transform.worldPosition': 'Posição no mundo, incluindo o efeito dos ancestrais.',
  'Transform.worldRotation': 'Orientação no mundo representada por um Quaternion.',
  'Transform.localScale': 'Escala nos eixos locais, em relação ao objeto pai.',
  'Transform.eulerAngles': 'Ângulos de rotação em graus.',
  'Transform.Translate':
    'Move o objeto pelo deslocamento fornecido. Multiplique a velocidade por Time.deltaTime.',
  'Transform.Rotate':
    'Aplica uma rotação em graus. Multiplique a velocidade em graus por segundo por Time.deltaTime.',
  Rigidbody: 'Corpo da física 3D. Aplique forças e torques em FixedUpdate para acompanhar o passo físico.',
  Rigidbody2D: 'Corpo da física XY. A velocidade angular é expressa em graus por segundo.',
  'Rigidbody2D.simulated': 'Suspende ou retoma a participação na física 2D. As velocidades são preservadas.',
  'Rigidbody2D.useAutoMass':
    'Calcula a massa pela área da forma e sua densidade. Desligar fixa a última massa calculada.',
  'Collider2D.density':
    'Massa por unidade de área. Ative useAutoMass no corpo dinâmico antes de escrever esse valor.',
  'Rigidbody2D.inertia':
    'Momento de inércia em torno do eixo Z. Aumentá-lo reduz a resposta ao mesmo torque.',
  'Rigidbody.angularVelocity': 'Velocidade angular mundial em radianos por segundo.',
  'Rigidbody2D.angularVelocity': 'Velocidade angular no eixo Z em graus por segundo.',
  'Rigidbody2D.gravityScale': 'Multiplicador da gravidade do corpo. Use zero para ignorar a gravidade.',
  'Rigidbody2D.AddTorque':
    'Aplica torque no eixo Z. Use ForceMode2D.Impulse para um impulso angular instantâneo.',
  'Rigidbody.AddTorque':
    'Aplica torque em eixos mundiais. A resposta depende da inércia, do modo de força e das travas.',
  AddRelativeTorque: 'Aplica torque nos eixos locais do corpo, considerando sua orientação.',
  GetAccumulatedTorque: 'Consulta o torque acumulado para o próximo passo.',
  AddForce: 'Aplica força em coordenadas mundiais. Use o modo Impulse para um impulso único.',
  AddRelativeForce: 'Aplica força na orientação local do corpo.',
  AddForceAtPosition: 'Aplica força em um ponto do mundo. Fora do centro de massa também produz torque.',
  MovePosition: 'Define a posição para o movimento do corpo. Use junto de FixedUpdate.',
  MoveRotation: 'Define a orientação do movimento físico. Em 2D, informe o ângulo em graus.',
  linearVelocity: 'Velocidade linear em unidades do mundo por segundo.',
  interpolation:
    'Escolhe como exibir a pose entre passos físicos. Os scripts continuam lendo a pose da simulação.',
  mass: 'Massa usada na resposta a forças e colisões.',
  Collider2D: 'Forma usada para contatos e consultas de física 2D.',
  Collider: 'Forma usada para detectar contatos ou atuar como sensor.',
  isTrigger: 'Ative para receber eventos de entrada e saída de um sensor sem bloquear o movimento.',
  Raycast: 'Dispara um raio a partir da origem na direção indicada. A distância e a máscara limitam a busca.',
  OverlapCircle: 'Procura um colisor que intersecta a região circular do plano XY.',
  Physics2D: 'Consultas e filtros de colisão para o plano XY.',
  Physics: 'Consultas, máscaras e filtros da física 3D.',
  Time: 'Tempo do jogo e duração dos passos de atualização.',
  'Time.deltaTime':
    'Duração da atualização em segundos. Multiplique uma velocidade por este valor para obter o deslocamento.',
  'Time.fixedDeltaTime': 'Duração de um passo fixo da simulação, em segundos.',
  'Time.time': 'Tempo de jogo transcorrido em segundos.',
  'Input.GetKeyDown': 'Verdadeiro no passo em que a tecla foi pressionada.',
  'Input.GetKey': 'Verdadeiro enquanto a tecla permanece pressionada.',
  'Input.GetKeyUp': 'Verdadeiro no passo em que a tecla foi solta.',
  'Input.GetAxis': 'Lê o valor de um eixo de entrada pelo nome.',
  'Debug.Log': 'Registra uma mensagem no console da Somnium durante a execução do jogo.',
  'SceneManager.LoadScene': 'Solicita a abertura de uma cena do projeto.',
  Vector2: 'Vetor de duas coordenadas, usado nos movimentos e nas consultas do plano XY.',
  Vector3: 'Vetor de três coordenadas. Representa uma posição, direção ou deslocamento.',
  Quaternion: 'Representa uma rotação. Use Euler para construir a orientação a partir de ângulos em graus.',
  Lerp: 'Interpola entre os dois valores. O parâmetro t varia de zero a um.',
  normalized: 'Vetor de mesma direção e magnitude unitária. Um vetor nulo continua nulo.',
  magnitude: 'Comprimento do vetor.',
  Distance: 'Distância entre os elementos informados.',
  Camera: 'Controla a projeção e a vista da cena.',
  'Camera.main': 'Referência à câmera principal, se a cena tiver uma.',
  Animator: 'Controlador de animação do objeto. Modifique seus parâmetros para comandar transições.',
  PlayerPrefs: 'Valores persistentes do jogador identificados por chaves.',
  SerializeField: 'Expõe um campo serializável privado no Inspetor.',
  SerializeFieldAttribute: 'Expõe um campo serializável privado no Inspetor.',
}

function help(key) {
  if (!key) return ''
  const [type, member] = key.split('.')
  const note = Object.hasOwn(descriptions, key)
    ? descriptions[key]
    : Object.hasOwn(descriptions, member)
      ? descriptions[member]
      : ''
  return note || (member ? 'Membro de ' + type + ' na API da Somnium.' : 'Tipo da API C# da Somnium.')
}

const hooks = {
  Awake: 'Inicializa referências do componente.',
  OnEnable: 'Executa quando o componente é habilitado.',
  Start: 'Executa uma vez antes da primeira atualização ativa.',
  FixedUpdate: 'Atualiza o corpo a cada passo de física.',
  Update: 'Atualiza a lógica do componente.',
  LateUpdate: 'Executa depois da atualização do jogo.',
  OnDisable: 'Executa quando o componente é desabilitado.',
  OnDestroy: 'Libera os recursos do componente ao destruí-lo.',
}
for (const dim of ['', '2D']) {
  for (const [phase, meaning] of [
    ['Enter', 'início'],
    ['Stay', 'permanência'],
    ['Exit', 'fim'],
  ]) {
    hooks['OnCollision' + phase + dim] =
      'Recebe o evento de ' + meaning + ' do contato ' + (dim || '3D') + '.'
    hooks['OnTrigger' + phase + dim] =
      'Recebe o evento de ' + meaning + ' da sobreposição com o sensor ' + (dim || '3D') + '.'
  }
}

function templates(file, source, before, inMethod) {
  const items = []
  const add = (name, note, code) => items.push({ name, note, code })
  if (/^\s*\w*\s*$/.test(source)) {
    const component = (ns, base) =>
      'using ' +
      ns +
      ';\n\npublic class ' +
      file +
      ' : ' +
      base +
      '\n{\n\tvoid Start()\n\t{\n\t\t$1\n\t}\n\n\tvoid Update()\n\t{\n\t\t$0\n\t}\n}'
    add(
      'somcomponente',
      'Cria um componente Somnium com o nome do arquivo.',
      component('Somnium', 'SomniumBehaviour'),
    )
    add(
      'somunity',
      'Cria um componente usando o adaptador da Unity.',
      component('UnityEngine', 'MonoBehaviour'),
    )
    return items
  }
  if (!/^\s*\w*$/.test(before)) return items
  if (!/\b(?:using\s+(?:Somnium|UnityEngine)|SomniumBehaviour|MonoBehaviour)\b/.test(source)) return items
  if (inMethod) {
    add('somlog', 'Envia um valor ao console da Somnium.', 'Debug.Log($1);$0')
    add(
      'somtecla',
      'Testa o instante do pressionamento de uma tecla.',
      'if (Input.GetKeyDown(KeyCode.${1:Space}))\n{\n\t$0\n}',
    )
    return items
  }
  for (const [name, note] of Object.entries(hooks)) {
    if (new RegExp('\\bvoid\\s+' + name + '\\s*\\(').test(source)) continue
    const dim = name.endsWith('2D') ? '2D' : ''
    const args = name.startsWith('OnCollision')
      ? 'Collision' + dim + ' contato'
      : name.startsWith('OnTrigger')
        ? 'Collider' + dim + ' outro'
        : ''
    add(name, note, 'void ' + name + '(' + args + ')\n{\n\t$0\n}')
  }
  if (!/\bvoid\s+Awake\s*\(/.test(source)) {
    for (const [dim, type] of [
      ['2d', 'Rigidbody2D'],
      ['3d', 'Rigidbody'],
    ])
      add(
        'somcorpo' + dim,
        'Guarda o corpo no início da simulação.',
        type + ' ${1:corpo};\n\nvoid Awake()\n{\n\t$1 = GetComponent<' + type + '>();\n\t$0\n}',
      )
  }
  add(
    'somcampo',
    'Cria um campo privado editável no Inspetor.',
    '[SerializeField] private ${1:float} ${2:velocidade} = ${3:5f};$0',
  )
  return items
}

module.exports = { help, templates, hooks }
