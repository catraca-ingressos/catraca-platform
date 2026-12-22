# Spike: lock na reserva de assento

Mede as estrategias de lock do [ADR-002](../../docs/adr/0002-lock-na-reserva-de-assento.md) com N requisicoes simultaneas no mesmo assento (CATRACA-22).

Cada rodada cria um assento livre, solta todas as tarefas ao mesmo tempo e confere no banco quantas reservas foram gravadas. O resultado sai em uma tabela Markdown com reservas por rodada, overbooking, recusas, erros e latencia (p50, p95, p99 e max).

O spike cria o schema `seat_lock_spike` e o apaga no fim. Ele nao toca nos schemas dos servicos.

## Como rodar

```bash
docker compose up -d postgres redis
dotnet run -c Release --project load-tests/SeatLockSpike -- --requests 1000 --rounds 5
```

| Opcao | Padrao | O que faz |
|---|---|---|
| `--requests` | 1000 | Requisicoes simultaneas por rodada |
| `--rounds` | 5 | Rodadas por estrategia |
| `--warmup-requests` | 100 | Requisicoes da rodada de aquecimento, descartada |
| `--max-pool-size` | 50 | Conexoes no pool do Postgres |
| `--strategies` | todas | Lista separada por virgula, com os nomes da tabela |
| `--postgres` | Postgres do `docker-compose.yml` | Connection string do Postgres |
| `--redis` | `localhost:6379` | Connection string do Redis |
| `--output` | - | Arquivo onde gravar a tabela, alem do console |

Se o Postgres ou o Redis do compose estiverem em outra porta, passe `--postgres` e `--redis`.

Os resultados registrados no ADR estao em [results](results).
