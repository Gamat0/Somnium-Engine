# Forças acumuladas em C#

Consulte a força em `FixedUpdate`, logo depois de aplicá-la. A simulação consome o acumulador uma vez antes de resolver os contatos. Uma força adicionada em `LateUpdate` fica para o passo seguinte.

## Corpos 3D

Em um corpo de 2 kg, o exemplo abaixo retorna 110 N em X para 20 ms e 60 N para 40 ms.

```csharp
var corpo = GetComponent<Rigidbody>();
corpo.mass = 2;
corpo.AddForce(Vector3.right * 10, ForceMode.Force);
corpo.AddForce(Vector3.right, ForceMode.VelocityChange);
var curta = corpo.GetAccumulatedForce(.02f);
var longa = corpo.GetAccumulatedForce(.04f);
```

`GetAccumulatedForce()` usa `Time.fixedDeltaTime`. O intervalo explícito deve ser finito e positivo. A consulta preserva o passo real. Apenas a contribuição de `Impulse` e `VelocityChange` varia com a duração consultada. O motor armazena a aceleração e a variação de velocidade no momento da aplicação. Se a massa mudar antes da simulação, a força equivalente passa a refletir a nova massa.

`maxLinearVelocity` limita o módulo da velocidade 3D antes do solucionador, em m/s. A direção é preservada. O padrão é 10¹⁶. O núcleo soma a gravidade, aplica o arrasto e limita a velocidade resultante antes de resolver os contatos. Uma colisão ainda pode mudar a velocidade.

No Inspetor do Windows ou da Web, selecione um corpo dinâmico 3D e abra **Corpo rígido → Movimento inicial → Limitar velocidade**. Na janela de física do Windows, a mesma opção fica em **Velocidade e rotação**. Ao ativar, o campo começa em 100 m/s. Digite o limite desejado e salve o projeto. O valor 0 continua ativo depois de reabrir. Para voltar ao padrão, desmarque a opção. Projetos sem o campo e valores de 10¹⁶ aparecem com a opção desligada.

## Corpos 2D

`Rigidbody2D.totalForce` soma forças contínuas em coordenadas mundiais. Atribua um vetor para substituir a soma ou `Vector2.zero` para zerá-la. O impulso 2D altera a velocidade imediatamente e fica fora da soma. A integração usa a massa efetiva do passo, inclusive com `useAutoMass`. Se `simulated` permanecer falso durante o passo, a força expira sem deslocar o corpo.

Use `AddForceX` e `AddForceY` nos eixos mundiais e `AddRelativeForceX` e `AddRelativeForceY` nos locais. Consulte os componentes em `linearVelocityX` e `linearVelocityY`.

### Limitar a distância por passo

`Physics2D.maxTranslationSpeed` controla o **deslocamento máximo por passo**. Um valor de 2 permite avançar até 2 m num passo de 1/60 s, o equivalente a 120 m/s. O limite se aplica ao comprimento do vetor no plano, depois do efeito dos eixos livres e do arrasto. Os subpassos de contato não multiplicam a distância permitida.

O valor inicial de uma cena nova em branco é 100. Para desativar, desmarque **Limitar translação** ou atribua `float.PositiveInfinity` durante a partida. O menor valor finito configurável é 0,0001. Projetos antigos sem esse campo continuam sem limite.

## Compatibilidade

- O conversor de scripts Unity adapta `AddForce` e `AddRelativeForce` para que a velocidade mude no passo físico, exceto no impulso 2D. A chamada 3D com um vetor usa força em newtons.
- Em scripts escritos diretamente para a Somnium, `AddForce(Vector3)` continua recebendo aceleração. Para aplicar newtons, indique `ForceMode.Force`. As chamadas tradicionais de força mostram a velocidade prevista antes do passo. Atribuir a velocidade substitui essa previsão. `AddExplosionForce` e `AddForceAtPosition` mantêm essa leitura também no código convertido.
- A extensão Somnium `ClearForce()` limpa as contribuições lineares pendentes. O torque e os impulsos 2D já aplicados permanecem intactos. Corpos inativos, estáticos ou cinemáticos ignoram forças.

Veja os [testes](../tests/body-force.ts), o [guia de contatos e gravidade](Contatos-e-Gravidade.md) e as referências Unity 6000.7 de [AddForce](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/rigidbody/addforce), [GetAccumulatedForce](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/rigidbody/getaccumulatedforce), [maxLinearVelocity](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/rigidbody/maxlinearvelocity) e [totalForce](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/rigidbody2d/totalforce).
