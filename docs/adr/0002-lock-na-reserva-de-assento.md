# ADR-002: Estrategia de lock na reserva de assento

**Status:** Proposto  
**Data:** 22/12/2026  
**Decisor:** Guilherme Verrone  
**Revisao:** Yasmin Batista  
**Validacao:** spike CATRACA-22

## 1. Contexto

O Catraca nao pode vender o mesmo assento duas vezes, mesmo quando milhares de pessoas tentam o mesmo lugar ao mesmo tempo. Pelo ADR-001, so o servico de Reservas decide quem fica com cada assento.

A Fila reduz quantas pessoas chegam juntas em Reservas, mas nao elimina a disputa: um evento popular abre com todos mirando os mesmos assentos, e a reserva automatica na vez (CATRACA-34) concentra rajadas no mesmo registro.

A estrategia de lock ja aparecia no planejamento (o termo de abertura preve Redis para locks e a CATRACA-27 exige Postgres e Redis reais), mas ainda nao estava registrada. A CATRACA-24 (reservar assento) depende desta decisao. Por isso medimos as opcoes antes de construir em cima delas (CATRACA-22).

## 2. Direcionadores

1. Zero overbooking, inclusive se o Redis falhar ou o lock expirar.
2. Resposta rapida para quem perde a disputa (409), sem ocupar conexao do Postgres.
3. Proteger o Postgres de rajadas no mesmo registro, para nao travar as reservas de outros assentos.
4. Ser simples de implementar na S02.

## 3. Opcoes consideradas

**Opcao A - UPDATE condicional no Postgres**

`update seats set status = 'held', reservation_id = $2 where id = $1 and status = 'available'`. Se afetou 1 linha, a reserva e gravada na mesma transacao. Se afetou 0, responde 409.

**Opcao B - SELECT ... FOR UPDATE no Postgres**

Abre transacao, trava a linha do assento com `for update`, confere o status e atualiza.

**Opcao C - Lock no Redis na frente do UPDATE condicional**

`SET seat-lock:{seatId} {tentativa} NX PX 5000`. Quem nao pega o lock recebe 409 sem tocar no Postgres. Quem pega executa a opcao A e libera o lock com compare-and-delete (script Lua). O Redis filtra, o Postgres garante.

Descartadas sem medir:

- **Lock so no Redis, sem Postgres:** a reserva some se o Redis reiniciar, e a venda precisa ser gravada no Postgres de qualquer forma.
- **Redlock com varios nos de Redis:** o ambiente tem um Redis so, e a correcao nao depende do Redis (ver decisao).

Tambem rodamos um **controle sem lock** (le o status e depois grava), so para provar que o teste detecta overbooking.

## 4. Como medimos

- App de console em [load-tests/SeatLockSpike](../../load-tests/SeatLockSpike).
- 1.000 tarefas liberadas ao mesmo tempo por um sinal de largada, todas tentando reservar o mesmo assento.
- 5 rodadas por estrategia, com assento novo a cada rodada. Uma rodada de aquecimento (100 requisicoes) e descartada.
- Cada tarefa faz o que uma requisicao de reserva faria: pega uma conexao do pool, executa a estrategia e mede a propria latencia.
- Pool de 50 conexoes, como uma instancia de Reservas. O Postgres local aceita 100 conexoes no total.
- O overbooking e conferido no banco, contando as linhas em `reservations` para o assento, e nao so pelas respostas.
- Fora do escopo: HTTP e validacao do token de vez. Medimos so a disputa pelo assento.
- Ambiente: macOS, 10 CPUs, .NET 10, PostgreSQL 17.12 e Redis 7.4.12 no Docker local.

## 5. Resultados

### 1.000 requisicoes simultaneas no mesmo assento (5 rodadas, pool de 50)

| Estrategia | Reservas por rodada | Rodadas com overbooking | Recusadas (409) | Erros | p50 (ms) | p95 (ms) | p99 (ms) | max (ms) | Duracao da rodada (ms) |
|---|---|---|---|---|---|---|---|---|---|
| Controle sem lock | 50 | 5 de 5 | 4.750 | 0 | 41,9 | 65,0 | 71,1 | 89,2 | 77 |
| A - UPDATE condicional | 1 | 0 de 5 | 4.995 | 0 | 40,8 | 66,6 | 79,2 | 86,6 | 71 |
| B - SELECT FOR UPDATE | 1 | 0 de 5 | 4.995 | 0 | 157,1 | 290,8 | 319,2 | 331,9 | 304 |
| C - Redis + UPDATE condicional | 1 | 0 de 5 | 4.995 | 0 | 1,2 | 1,8 | 1,9 | 3,6 | 3 |

### Rodadas complementares

| Cenario | Estrategia | Reservas por rodada | Erros | p99 (ms) | Duracao da rodada (ms) |
|---|---|---|---|---|---|
| 5.000 requisicoes, 3 rodadas, pool de 50 | A - UPDATE condicional | 1 | 0 | 377,2 | 346 |
| | B - SELECT FOR UPDATE | 1 | 0 | 1.452,0 | 1.469 |
| | C - Redis + UPDATE condicional | 1 | 0 | 11,0 | 14 |
| 1.000 requisicoes, 5 rodadas, pool de 90 | A - UPDATE condicional | 1 | 0 | 83,6 | 82 |
| | B - SELECT FOR UPDATE | 1 | 0 | 337,6 | 325 |
| | C - Redis + UPDATE condicional | 1 | 0 | 3,9 | 4 |

As saidas completas estao em [load-tests/SeatLockSpike/results](../../load-tests/SeatLockSpike/results).

### Leitura

1. **O teste detecta overbooking.** Sem lock, cada rodada vendeu o assento 50 vezes, exatamente o tamanho do pool: todas as requisicoes da primeira leva leram "livre" antes de qualquer uma gravar.
2. **As tres opcoes sao corretas.** Em todas as rodadas houve exatamente 1 reserva, 0 erros e nenhuma rodada sem reserva.
3. **SELECT FOR UPDATE e cerca de 4 vezes mais lento que o UPDATE condicional.** No FOR UPDATE, cada perdedor tambem trava a linha e espera a sua vez, entao todos passam em fila. No UPDATE condicional, quem chega depois do commit le `held` e sai sem travar nada.
4. **So com Postgres, a latencia cresce junto com a rajada.** De 1.000 para 5.000 requisicoes, o p99 do UPDATE condicional foi de 79 para 377 ms. Aumentar o pool de 50 para 90 nao ajudou (p99 de 79 para 84 ms): o gargalo e a linha disputada, nao o pool. Em 50 mil, a projecao e de segundos com o pool inteiro preso em um assento, o que atrasa as reservas de todos os outros.
5. **Com Redis na frente, os perdedores nunca chegam ao Postgres.** O p99 ficou em 1,9 ms com 1.000 requisicoes e em 11 ms com 5.000. So o vencedor usa uma conexao do banco.

## 6. Decisao

Confirmada a opcao C: lock no Redis na frente do UPDATE condicional no Postgres.

1. **O Postgres e a fonte da verdade.** Uma reserva so existe se o `update ... where status = 'available'` afetar 1 linha, na mesma transacao que grava a reserva.
2. **O Redis e um filtro.** `SET seat-lock:{seatId} {tentativa} NX PX 5000`. Sem lock, responde 409 na hora. Com lock, executa o UPDATE condicional e libera o lock com compare-and-delete, para nunca apagar o lock de outra tentativa.
3. **SELECT FOR UPDATE nao sera usado** para disputar assentos.

## 7. Consequencias

### Beneficios

- Os 999 perdedores de uma rajada respondem em poucos milissegundos e nao ocupam conexao do Postgres.
- Uma disputa em um assento nao atrasa as reservas dos outros assentos.
- A correcao nao depende do Redis: o UPDATE condicional sozinho ja garantiu zero overbooking.

### Cuidados e regras

- **Redis fora do ar:** o UPDATE condicional continua garantindo zero overbooking, so que mais lento (p99 de 79 ms em 1.000 requisicoes). A CATRACA-24 decide se Reservas segue so com o Postgres ou responde 503.
- **TTL do lock nao e TTL da reserva.** O lock dura 5 s, muito acima da transacao (p99 abaixo de 100 ms), e so protege a disputa. Os 10 minutos da reserva ficam no Postgres (`expires_at`). Se o lock expirar no meio da transacao, o UPDATE condicional ainda impede a segunda reserva.
- **Perdedor recebe 409 mesmo se o vencedor falhar depois.** O assento continua livre e volta a aparecer no mapa na proxima consulta. Nao gera overbooking.
- **Toda mudanca de estado do assento segue a mesma regra condicional,** para que pagamento atrasado e vencimento da reserva nunca disputem o assento:
  - confirmar a venda: `where status = 'held' and reservation_id = $reserva`
  - liberar a reserva vencida (CATRACA-25): `where status = 'held' and expires_at < now()`
- A CATRACA-27 deve provar o zero overbooking tambem sem o Redis, com so o UPDATE condicional.

## 8. Limites do spike

- Um processo, uma instancia de Reservas, sem HTTP, em Docker local. Os numeros absolutos vao mudar em outro ambiente: o que vale e a comparacao entre as opcoes.
- Nao testamos queda do Redis no meio da rodada nem varias instancias disputando o mesmo assento. Esses casos ficam para a CATRACA-27 e o teste de carga da CATRACA-35.

## 9. Quando revisar esta decisao

A decisao devera ser revisada caso:

- O teste de carga da CATRACA-35 mostre o Postgres como gargalo mesmo com o Redis na frente.
- O Redis passe a rodar com replica ou cluster. Um failover pode perder locks: a correcao continua garantida pelo Postgres, mas a protecao contra rajadas precisa ser medida de novo.

## 10. Como reproduzir

```bash
docker compose up -d postgres redis
dotnet run -c Release --project load-tests/SeatLockSpike -- --requests 1000 --rounds 5
```

Opcoes e detalhes em [load-tests/SeatLockSpike/README.md](../../load-tests/SeatLockSpike/README.md).
