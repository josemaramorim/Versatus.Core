# Contrato — Domínio e Período (E2)

> **Implementado no E2-T06 (2026-12-23).** Controllers em
> `Api/Controllers/{Dominio,DominioPeriodo}Controller.cs`; `record`s em
> `Domain/DTOs/DominioDtos.cs` (cadastro e consultas, E2-T04) e `Domain/DTOs/DominioPeriodoDtos.cs`
> (operações de período, E2-T06); conversão DTO ↔ comando em `Application/Services/PeriodoDtoMapper.cs`.
> Campos = colunas de `analysis/E2-dominio.md §2`; enums pelo valor inteiro do banco
> (`TipoFormaPagto` 122 = Dinheiro, 123 = Cheque emitido…; `PeriodoStatus` 1..5).
> Erro de negócio → `400 { message, errors[] }` (`ValidationError`), com as mensagens do legado
> (`MensagensPeriodo`). Sem React nesta rodada (decisão do usuário: frontend só no núcleo E3/E4/E6/E9).

**Contexto:** empresa, filial e usuário logado vêm de `IContextoExecucao` (claims). As operações de
período agem sempre em nome do **usuário logado** — como no legado, a rota não recebe filial.

## `Dominio` — cadastro (OP-E2-01/02) e consultas (OP-E2-17/18)

| Rota | Verbo | Request | Response | Códigos | CQRS |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `/api/financeiro/dominio/paginado` | GET | `[FromQuery] FiltroDominioDto` (texto, ativo?, page, limit) | `PagedResult<DominioListaDto>` | 200 | Read |
| `/api/financeiro/dominio/{idFilial}/{id}` | GET | — | `DominioDto` (com `Usuarios[]` e `Responsaveis[]`) | 200 / 404 | Read |
| `/api/financeiro/dominio` | POST | `SalvarDominioDto` | `DominioDto` | 201 / 400 | Write |
| `/api/financeiro/dominio/{idFilial}/{id}` | PUT | `SalvarDominioDto` | `DominioDto` | 200 / 400 / 404 | Write |
| `/api/financeiro/dominio/{idFilial}/{id}` | DELETE | — | — | 204 / 400 / 404 | Write |
| `/api/financeiro/dominio/{idFilial}/{id}/ultimo-fechamento` | GET | — | `UltimoFechamentoDto` | 200 / 404 (nunca fechou) | Read |
| `/api/financeiro/dominio/do-usuario?idUsuario=` | GET | sem `idUsuario` = logado | `DominioDto` | 200 / 404 | Read |
| `/api/financeiro/dominio/usuario-padrao` | GET | — | `UsuarioPadraoDto(IdUsuario?)` | 200 / 400 (VAL-E2-28) | Read |
| `/api/financeiro/dominio/central` | GET | — | `CentralDominioDto` (podeAbrir, podeFechar, 3 grades) | 200 | Read |

`SalvarDominioDto`: `Usuarios[]` = `DominioUsuarioItemDto(IdUsuario, UsuarioPrincipal, IdUsuarioSalvo?)`
e `Responsaveis[]` = `DominioResponsavelItemDto(IdDominioPai, DominioPaiPrincipal, IdDominioPaiSalvo?)`;
o `*Salvo` é o valor que a linha tinha ao ser carregada (`null` = linha nova) — base de VAL-E2-30/36.
PK (sequencial por filial), auditoria, saldos e período corrente são do servidor.
Regras: `VAL-E2-01, 07..15, 28..37, 42, 50` (E2-T04).

## `DominioPeriodo` — consultas (OP-E2-13/14/15/18)

| Rota | Verbo | Request | Response | Códigos | CQRS |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `/api/financeiro/dominio-periodo/status?idUsuario=` | GET | sem `idUsuario` = logado | `PeriodoStatusDto(Status)` | 200 | Read |
| `/api/financeiro/dominio-periodo/atual` | GET | — | `PeriodoAtualDto(IdDominioPeriodo?)` | 200 / 400 (VAL-E2-42) | Read |
| `/api/financeiro/dominio-periodo/{id}/info` | GET | — | `InfoPeriodoDto` | 200 | Read |
| `/api/financeiro/dominio-periodo/{id}/valor-abertura` | GET | — | `ValorAberturaDto(Valor)` | 200 | Read |
| `/api/financeiro/dominio-periodo/caixas-abertos` | GET | — | `int[]` (caixas com período aberto na filial) | 200 | Read |
| `/api/financeiro/dominio-periodo/pode-editar-caixa-banco?validarBanco=` | GET | — | `PodeEditarCaixaBancoDto(Pode)` | 200 | Read |
| `/api/financeiro/dominio-periodo/{id}/fechamento/conferencia` | POST | `FormaInformadaDto[]?` (vazio = tela ao abrir) | `FechamentoPeriodoDto` | 200 / 400 | Read |

`conferencia` é POST só porque recebe a lista do que o usuário contou; **não grava**. Devolve as
formas com saldo, as divergentes e os totais **sem arredondamento extra** (Q1); no cheque emitido
`ValorCalculado` = quantidade de folhas de talão (Q8). Com cheque emitido no período, responde 400
enquanto a porta de cheques do E9 não existir.

## `DominioPeriodo` — operações (OP-E2-03..08) — 1 transação por handler

| Rota | Verbo | Request | Response | Códigos | Handler |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `/api/financeiro/dominio-periodo/abrir` | POST | `AbrirPeriodoDto(IdUsuarioCaixa, IdUsuarioSangria, Valor)` | `OperacaoPeriodoDto(IdDominioPeriodo)` | 200 / 400 | `AbrirPeriodoHandler` (OP-E2-03) |
| `/api/financeiro/dominio-periodo/fechar` | POST | `FecharPeriodoDto(IdUsuarioCaixa, IdUsuarioSuprimento, Formas[])` | `OperacaoPeriodoDto` | 200 / 400 | `FecharPeriodoHandler` (OP-E2-04 + tesouraria OP-E2-05) |
| `/api/financeiro/dominio-periodo/suprimento-dinheiro` | POST | `SuprimentoDinheiroDto(IdUsuarioSuprimento, Valor)` | `LanctoPeriodoDto(IdDominioPeriodoLacto)` | 200 / 400 | `SuprimentoDinheiroHandler` (OP-E2-08) |
| `/api/financeiro/dominio-periodo/padrao/abrir` | POST | `AbrirDominioPadraoDto(IdDominio?, Descricao?, IdCaixaBanco, Usuarios[]?, IdsPerfis[]?)` | `OperacaoPeriodoDto` | 200 / 400 | `AbrirDominioPadraoHandler` (OP-E2-06) |
| `/api/financeiro/dominio-periodo/padrao/fechar` | POST | — | `OperacaoPeriodoDto` | 200 / 400 | `FecharDominioPadraoHandler` (OP-E2-07) |

Respostas com id `0` são saídas **sem gravação e sem erro** herdadas do legado: no suprimento,
quando o usuário logado não tem período atual; no fechamento do padrão, quando o padrão não tem
período. A origem do suprimento é sempre o usuário logado.

**Indisponível até os épicos donos (decisão D4):** abertura/fechamento **com dinheiro** gera
`MovimentoFinanceiro` (E5) e abertura/fechamento do domínio padrão mexe em talões e cheques
recebidos (E9). As portas `IGeradorMovimentoPeriodo` e `IChequePeriodoPorta` estão com a
implementação pendente, que **recusa** a operação (400) com mensagem explícita. Abrir sem dinheiro
funciona. Suprimento de cheques (OP-E2-09) é do E9.

Regras: `VAL-E2-01..06, 16, 17, 19..27, 38..41, 43..49` (E2-T05).

## Pendente

- `POST /api/financeiro/dominio/saldo/recalcular` — recálculo do saldo do domínio da filial
  (OP-E2-16, `SaldoDominioService.RecalcularAsync`). O serviço é do **E2-T08** (PR #41, ainda não
  mesclado quando o E2-T06 foi feito); o endpoint entra quando o #41 estiver em `develop`. No legado
  o recálculo é disparado pela tela genérica `FRecalculoSaldos` (acesso.global).
- Rollback das operações contra o SQL Server: os testes de operação rodam em InMemory (sem
  transação). O banco de dev não tem domínio padrão configurado nem perfil que trabalhe com domínio,
  então as chamadas reais param na validação. Validar o rollback exige preparar esses dados no
  banco (ver o Log de Progresso).
