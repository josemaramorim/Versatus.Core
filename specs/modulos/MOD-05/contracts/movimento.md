# Contrato — Movimento e Formas (E5)

> **E5-T07a (2026-12-27):** movimento (listagem, detalhe, lançamento manual, valores padrão da edição), item financeiro e
> recálculo do saldo. Controllers em `Api/Controllers/{Movimento,ItemFinanceiro}Controller.cs`; `record`s em
> `Domain/DTOs/{Movimento,ItemFinanceiro}Dtos.cs`. **E5-T07b:** conciliação e transferência (seções abaixo, a completar).
> Empresa e filial vêm do usuário logado (`IContextoExecucao`), como no E2 e no E4. Erro de negócio → `400
> { message, errors[] }` (`ValidationError(Campo, Mensagem)`); registro inexistente → `404`. Enums pelo valor inteiro do banco.

## Movimento — `/api/financeiro/movimento`

| Rota | Verbo | Request | Response | Códigos | CQRS | Cobre |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `/paginado` | GET | `[FromQuery] FiltroMovimentoDto` (idCaixaBanco?, dataInicial?, dataFinal?, situacao?, natureza?, texto?, page, limit) | `PagedResult<MovimentoListaDto>` | 200 | Read | listagem da `FMovimentoCaixaBanco` |
| `/{id}` | GET | — | `MovimentoDto` | 200 / 404 | Read | — |
| `/` | POST | `GravarMovimentoDto` (`Movimento: MovimentoEdicaoDto`, `ConfirmarSaldo`, `RateioInformado`) | `MovimentoDto` | 201 / 400 | Write | OP-E5-43 → OP-E5-01 |
| `/{id}` | PUT | `GravarMovimentoDto` | `MovimentoDto` | 200 / 400 / 404 | Write | OP-E5-43 → OP-E5-02 (VAL-E5-95) |
| `/{id}` | DELETE | — | — | 204 / 400 / 404 | Write | OP-E5-43 → OP-E5-03 |
| `/edicao/novo` | POST | — | `MovimentoEdicaoDto` | 200 | — (sem gravar) | OP-E5-06 (`SugerirDataAtual`) |
| `/edicao/caixa-banco` | POST | `EdicaoMovimentoIdDto` (`Movimento`, `Id`) | `MovimentoEdicaoDto` | 200 / 400 | — | OP-E5-05 (`LimparOperacao`) |
| `/edicao/operacao` | POST | `EdicaoMovimentoIdDto` | `MovimentoEdicaoDto` | 200 / 400 | — | OP-E5-05 (VAL-E5-19, conciliado, histórico, natureza, movimento de entidade) |
| `/edicao/natureza` | POST | `EdicaoMovimentoNaturezaDto` (`Movimento`, `Natureza`) | `MovimentoEdicaoDto` | 200 / 400 | — | VAL-E5-18 |
| `/edicao/natureza-entidade` | POST | `EdicaoMovimentoNaturezaDto` | `MovimentoEdicaoDto` | 200 / 400 | — | VAL-E5-18 |
| `/edicao/lanca-movto-entidade` | POST | `EdicaoMovimentoLancaEntidadeDto` (`Movimento`, `LancaMovtoEntidade`) | `MovimentoEdicaoDto` | 200 | — | `LimparEntidadeMovto` |
| `/recalculo-saldo` | POST | `RecalcularSaldoDto` (data?, idCaixaBanco?, todasContasCaixa, todasContasBanco) | `{ message }` | 200 / 400 | Write | OP-E5-44 (VAL-E5-98..100) |

- **Listagem:** SQL só-leitura na view `VWLMOVIMENTOFINANCEIRO` (a `MovimentoFinanceiroConsulta` do legado), com as
  colunas da view em `MovimentoListaDto`. `texto` procura no documento e no histórico. O legado não define ordem; aqui,
  data e id do movimento. Paginação em memória depois do `ToListAsync()` (Artigo VII.5). **Q28:** a view liga a situação e
  o processo de origem por `INNER JOIN`, então um movimento sem processo de origem não aparece na lista (como no legado).
- **Confirmação do saldo (DÚVIDA-E5-12 / VAL-E5-26):** no POST e no PUT, sem `ConfirmarSaldo` e com o valor acima do saldo
  em dinheiro do período, a resposta é `400` com o erro no campo `ConfirmarSaldo` e a mensagem do legado (valor e saldo
  formatados). A tela pergunta e reenvia com `ConfirmarSaldo = true`.
- **Alteração:** o corpo é o movimento como o GET devolveu (`MovimentoEdicaoDto`), só com histórico, documento e entidade
  mudados; qualquer outro campo diferente do gravado é recusado (VAL-E5-95). O id do corpo tem de ser o da rota.
- **Valores padrão (`/edicao/*`):** o corpo leva o movimento em edição; a resposta traz o movimento com os padrões
  aplicados. Nada é gravado. A tela da E5-T09 chama ao trocar o campo, como os setters do legado.
- **Rateio:** `RateioInformado = true` é recusado (porta pendente do MOD-02, VAL-E5-20).
- **Sem rota:** a atualização só do documento (`OP-E5-08`, `MovimentoFinanceiroUpdate`) é chamada pelos processos donos
  do movimento, não pela tela.

`MovimentoEdicaoDto`: `IdMovimentoFinanceiro` (0 no novo), `IdCaixaBanco`, `IdOperacao`, `DataMovimento`, `Historico`,
`IdNatureza`, `Valor`, `Documento`, `Conciliado`, `DataConciliacao`, `IdEntidade`, `LancaMovtoEntidade`,
`IdNaturezaEntidade`, `TipoEntidade`, `IdProcessoOrigem`. `MovimentoDto`: todas as colunas de `FINMOVIMENTO`.

## Item financeiro — `/api/financeiro/item-financeiro` (CRUD Padrão)

| Rota | Verbo | Request | Response | Códigos | CQRS | Cobre |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `/paginado` | GET | `[FromQuery] FiltroItemFinanceiroDto` (texto?, ativo?, page, limit) | `PagedResult<ItemFinanceiroListaDto>` | 200 | Read | — |
| `/{id}` | GET | — | `ItemFinanceiroDto` (com `Operacoes` da filial) | 200 / 404 | Read | — |
| `/` | POST | `SalvarItemFinanceiroDto` | `ItemFinanceiroDto` | 201 / 400 | Write | OP-E5-25, 27 (VAL-E5-51..57) |
| `/{id}` | PUT | `SalvarItemFinanceiroDto` | `ItemFinanceiroDto` | 200 / 400 / 404 | Write | OP-E5-25, 27 |
| `/{id}` | DELETE | — | — | 204 / 400 / 404 | Write | OP-E5-26 (item em uso → 400) |

O item é global (`FINITEMFINANCEIRO` sem filial na PK); as operações do item (`FINITEMFINANCEIROOPERACAO`) ficam na
filial do usuário logado.

## Conciliação bancária — E5-T07b

A completar na E5-T07b: consultas (OP-E5-42, CALC-E5-24) e gravação em lote (OP-E5-41).

## Transferência entre contas — E5-T07b

A completar na E5-T07b: valores padrão (OP-E5-40, VAL-E5-84/85) e execução (OP-E5-39).
