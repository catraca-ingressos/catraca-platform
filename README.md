# Catraca

Venda de ingressos com alta concorrencia: fila virtual, reserva com
tempo limite e zero overbooking, mesmo com 50 mil pessoas no mesmo assento.
Projeto de estudo · 7/dez/2026 a 5/jan/2027

Arquitetura: quatro servicos .NET (Catalogo, Fila, Reservas, Pagamento).
Por que: docs/adr/0001-divisao-do-backend.md

## Como rodar

### Requisitos

- [.NET SDK](https://dotnet.microsoft.com/download) na versao do `global.json`
- [Docker](https://www.docker.com/products/docker-desktop/) com Docker Compose

### Subir as dependencias

Postgres, Redis e Kafka sobem com um comando, a partir da raiz do repositorio:

```bash
docker compose up -d --wait
```

O `--wait` so volta quando os tres estiverem saudaveis (healthcheck).

| Servico  | Porta local | Imagem               |
|----------|-------------|----------------------|
| Postgres | 5432        | postgres:17-alpine   |
| Redis    | 6379        | redis:7-alpine       |
| Kafka    | 9092        | apache/kafka:3.9.0   |

As portas ficam abertas so em `127.0.0.1`, ou seja, apenas na sua maquina.
Os dados persistem entre `docker compose down` e `up`.

Para parar: `docker compose down`. Para parar e apagar os dados: `docker compose down -v`.

### Configuracao dos servicos

Os servicos .NET leem a conexao da configuracao do ASP.NET Core. Os valores locais
ja estao no `appsettings.Development.json` de cada servico, entao `dotnet run` funciona
sem configurar nada depois de `docker compose up`.

| Chave                          | Valor local                                                                 |
|--------------------------------|-----------------------------------------------------------------------------|
| `ConnectionStrings:Postgres`   | `Host=localhost;Port=5432;Database=catraca;Username=catraca;Password=catraca_dev` |
| `ConnectionStrings:Redis`      | `localhost:6379`                                                            |
| `Kafka:BootstrapServers`       | `localhost:9092`                                                            |

O Postgres so aparece em Catalogo, Reservas e Pagamento. A Fila usa Redis e Kafka.

Variaveis de ambiente tem prioridade sobre o arquivo, com `__` no lugar de `:`.
Por exemplo, para apontar para outra porta ou rodar dentro da rede do compose:

```bash
export ConnectionStrings__Postgres="Host=postgres;Port=5432;Database=catraca;Username=catraca;Password=catraca_dev"
export ConnectionStrings__Redis="redis:6379"
export Kafka__BootstrapServers="kafka:29092"
```

O `.env` (copie de `.env.example`) configura **somente o Docker Compose**, como portas e
senha do Postgres. O ASP.NET Core nao le o `.env`. Se mudar a porta ou a senha la, atualize
a conexao dos servicos com as variaveis acima. O `.env` nao e versionado, e as senhas do
repositorio sao apenas de desenvolvimento local.

### Autenticacao do comprador (desenvolvimento)

Os endpoints de compra exigem um JWT (`Authorization: Bearer <token>`) assinado com uma
chave de desenvolvimento (HS256). Sem token, ou com token invalido ou expirado, a resposta
e `401`. O id do comprador vem do claim `sub`.

A chave **nao fica no repositorio**: cada pessoa gera a sua e exporta como variavel de
ambiente, a mesma para os servicos e para o script de tokens (minimo de 32 bytes).

```bash
export Authentication__DevelopmentSigningKey="$(openssl rand -base64 48)"
```

Para gerar tokens para o k6 (por padrao 10 mil tokens, validos por 24h):

```bash
dotnet run load-tests/generate-buyer-tokens.cs [quantidade] [arquivo] [horas]
```

O arquivo padrao e `load-tests/buyer-tokens.json` (ignorado pelo git), uma lista de
`{ "buyerId": "...", "token": "..." }`. Para testar: `GET /buyers/me` no Reservas.

### Build e testes

```bash
dotnet build Catraca.slnx
dotnet test Catraca.slnx
```

## Padrões do Projeto

### 1.1 - Commits

Cada commit registra uma única mudança lógica, completa e que funciona sozinha e seguir a estrutura:

```
tipo: descrição
```

Sendo `tipo` um dos seguintes:

| Tipo       | Quando usar                                         |
| ---------- | --------------------------------------------------- |
| `feat`     | Nova funcionalidade                                 |
| `refactor` | Mudança de código sem alterar comportamento         |
| `fix`      | Correção de bug                                     |
| `chore`    | Tarefas de manutenção (build, dependências, config) |
| `docs`     | Alterações na documentação                          |

E `descrição` uma breve explicação, **em inglês**, do que foi feito.

Exemplos:

```
feat: add virtual queue endpoint
fix: prevent double booking on seat reservation
docs: add project standards to README
```

Os commits não devem ter Co-Author.

### 1.2 - Clean code

Todo o código é escrito **em inglês**: variáveis, funções, classes, arquivos,
tabelas, eventos e **rotas**. Os nomes do domínio seguem a coluna "No codigo"
do [glossário](docs/glossario.md).

- Nomes claros e objetivos, sem abreviações ou nomes genéricos: `reservation`, não `res` ou `data`.
- Funções começam com verbo (`ReserveSeat`) e booleanos leem como pergunta (`isExpired`).
- Rotas no plural e em kebab-case: `GET /events/{eventId}/seats`, não `/eventos/{id}/assentos`.

Comentários:

- Não comente o que o código já diz. Se precisa de comentário para entender,
  renomeie ou extraia uma função com nome melhor.
- Não deixe código comentado: o histórico fica no git.
- Não deixe `TODO` sem card no Jira (`// TODO CATRACA-123: ...`).
- Comentário só quando explica o **porquê** de algo que o código não consegue
  mostrar: uma decisão não óbvia, uma restrição externa, um workaround com link.

Detalhes e exemplos: [docs/padroes.md](docs/padroes.md).

## Time

Guilherme Verrone (PM / Tech Lead) · Yasmin Batista (Engenharia)
