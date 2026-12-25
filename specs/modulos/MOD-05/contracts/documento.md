# Contrato — Documento Financeiro e Parcela (E4)

> Reescrito na E4-T08a (2026-12-25) a partir do implementado nas E4-T05..T07 (decisão do usuário: o rascunho do
> `/plan` era anterior à análise). Padrão de tela: **operação/consulta** (`FDocumento`, `FDocumentoManutencao`,
> `FDocumentoConsulta` herdam `FBaseProcesso`) — não é CRUD simples.
>
> - **Empresa e filial** vêm do usuário logado (`IContextoExecucao`), como no E2 — não estão na rota.
> - **Erros de negócio** → `400 { message, errors[] }` (`message` = 1ª mensagem, no texto do legado).
>   Documento inexistente nas operações → `404`.
> - **API sem estado:** a edição (valores padrão da `FDocumento`) recebe o documento em edição e devolve o documento
>   com os padrões aplicados, **sem gravar**; a tela segue editando e grava no fim (POST/PUT).
> - DTOs: `Domain/DTOs/DocumentoDtos.cs` (consulta) e `Domain/DTOs/DocumentoEdicaoDtos.cs` (entrada/edição).

## Consulta — `api/financeiro/documento` e `api/financeiro/parcela` (OP-E4-27)

| Rota | Verbo | Request | Response | Códigos |
| :--- | :--- | :--- | :--- | :--- |
| `/documento/paginado` | GET | `[FromQuery] FiltroDocumentoDto` (idEntidade?, pagarReceber?, idSituacao?, idOperacao?, numeroDocumento?, emissaoDe/Ate?, vencimentoDe/Ate?, page, limit) | `PagedResult<DocumentoListaDto>` — desde a E4-T09a1 com `nomeEntidade` (GLOENTIDADE.NOME) e `descricaoOperacao` (GLOOPERACAO.DESCRICAO), lidos só para os ids da página (DÚVIDA-FD1) | 200 |
| `/documento/{id}` | GET | — | `DocumentoDto` (cabeçalho) | 200 / 404 |
| `/documento/{id}/completo` | GET | — | `DocumentoCompletoDto` (parcelas com movimentos, tributos, itens, comissionados, cartão) | 200 / 404 |
| `/documento/{id}/parcela/{numeroParcela}` | GET | — | `DocumentoParcelaDto` | 200 / 404 |
| `/documento/{id}/possui-movimento` | GET | — | `bool` (VAL-E4-12) | 200 |
| `/documento/{id}/possui-boleto` | GET | — | `bool` | 200 |
| `/parcela/paginado` | GET | `[FromQuery] FiltroParcelaDto` (idEntidade?, idSituacao?, idPortador?, vencimentoDe/Ate?, boleto?, page, limit, pagarReceber?, emissaoDe/Ate?, numeroDocumento? — E4-T09b) | `PagedResult<DocumentoParcelaListaDto>` (+ complemento, valorPendente, siglaTipoDocumento, nomeEntidade — E4-T09b) | 200 |
| `/parcela/{id}` | GET | — | `DocumentoParcelaDto` (com movimentos) | 200 / 404 |
| `/parcela/{id}/movimentos` | GET | — | `DocumentoMovtoDto[]` | 200 |
| `/parcela/{id}/liquidacoes` | GET | — | `int[]` (ids das liquidações) | 200 |

## Operações — `api/financeiro/documento` (1 handler = 1 transação)

| Rota | Verbo | Request | Response | Códigos | Handler |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `/documento` | POST | `GravarDocumentoDto` (`documento`: `DocumentoEdicaoDto`; `parcelas`: `Nenhum` \| `GerarPelaCondicao` \| `RecalcularValores`) | `DocumentoCompletoDto` (`Location` → `/{id}/completo`) | 201 / 400 | `IncluirDocumentoHandler` (OP-E4-01) |
| `/documento/{id}` | PUT | `GravarDocumentoDto` (o `documento.idDocumento` tem de ser o da rota) | `DocumentoCompletoDto` | 200 / 400 / 404 | `AlterarDocumentoHandler` (OP-E4-01) |
| `/documento/{id}` | DELETE | — | — | 204 / 400 / 404 | `ExcluirDocumentoHandler` (OP-E4-02) |
| `/documento/{id}/cancelar` | POST | `CancelarDocumentoDto` (parcelas[], motivo, dataMovimento) | `DoctoCanceladoDto` | 200 / 400 / 404 | `CancelarDocumentoHandler` (OP-E4-10) |
| `/documento/{id}/manutencao` | PUT | `ManutencaoDocumentoDto` (numeroDocumento, numeroCedente, historico, parcelas[]?, itensFinanceiros[]?, alterarRateio) | `DocumentoCompletoDto` | 200 / 400 / 404 | `ManutencaoDocumentoHandler` (OP-E4-12/22) |

- Na alteração, o que a tela não edita (liquidado, cancelado, revertido, auditoria de inclusão, liberação, origem;
  na parcela, aprovação e boleto) vem do documento gravado (E4-T07a1).
- Manutenção: `parcelas` = só as editadas; `itensFinanceiros` null = não mexer, lista = lista final; `alterarRateio`
  ligado é recusado até o rateio do MOD-02 (E4-T07c).
- Comissão e rateio (MOD-02, não migrados) recusam só quando a regra se aplica (portas pendentes — E4-T05b/T07).

## Edição — `api/financeiro/documento/edicao/*` (valores padrão da `FDocumento`, E4-T07a2; não grava)

Todas `POST`, resposta `DocumentoEdicaoDto` (200) ou 400.

| Rota | Request | Legado |
| :--- | :--- | :--- |
| `edicao/acao-padrao` | `DocumentoEdicaoDto` | `SetDefaultAcao` (parâmetro `AcaoPadraoDoctoFinanceiro`) — OP-E4-14 |
| `edicao/pagar-receber` | `EdicaoPagarReceberDto` (documento, pagarReceber) | `PagarReceber.set` — OP-E1-07 |
| `edicao/entidade` | `EdicaoIdDto` (documento, id) | `IdEntidade.set` (condição, itens e comissionado padrão) — OP-E4-07/08 |
| `edicao/operacao` | `EdicaoIdDto` | `IdOperacao.set` (histórico, tipo de documento, cobrança, tributos; no cartão, item da taxa) — OP-E1-07, OP-E4-05/09 |
| `edicao/condicao-pagamento` | `EdicaoIdDto` | `IdCondicaoPagamento.set` (gera as parcelas) — OP-E1-08, OP-E4-06 |
| `edicao/valor` | `EdicaoValorDto` (documento, valor) | `Valor.set` (base dos tributos e parcelas) — OP-E4-15 |
| `edicao/tributo/adicionar` | `EdicaoIdDto` (id = tributo) | `DocumentoTributoLista.Add` — OP-E4-04/15 |
| `edicao/tributo/remover` | `EdicaoIdDto` (id = tributo) | remoção do tributo — OP-E4-04 |
| `edicao/tributo/percentual` | `EdicaoTributoDto` (documento, idTributo, valor) | `DocumentoTributo.Percentual.set` — OP-E4-04 |
| `edicao/tributo/valor` | `EdicaoTributoDto` | `DocumentoTributo.Valor.set` — OP-E4-04 |
| `edicao/taxa-cartao` | `EdicaoIdDto` (id = item financeiro alterado) | `AposAlterarValorItemFinanceiro` — OP-E4-15 |
| `edicao/item-financeiro/adicionar` | `EdicaoIdDto` (id = item financeiro) | `DoctoItemFinanceiro.IdItemFinanceiro.set` (cálculo, aplicar, dias e valor do cadastro); repetido → VAL-E4-19; operação → VAL-E4-14 — E4-T09a2 |
| `edicao/item-financeiro/remover` | `EdicaoIdDto` (id = item financeiro) | remoção da linha da grade — E4-T09a2 |
| `edicao/valor-convertido` | `DocumentoEdicaoDto` → `ValorConvertidoDto` | `CalcularValorConvertido` — OP-E1-09 |

Mensagens da API sem texto no legado: "O documento do corpo ({0}) não é o da rota ({1}).", "O tributo {0} não está no
documento.", "O item financeiro {0} não está no documento.", "O item financeiro {0} não existe.".

`GET tipo-documento/{id}/sequencial` → `bool` (200) ou 404 — se o tipo de documento gera o número (UI-D04 / VAL-E4-02;
E4-T09a2). Leitura do cadastro do MOD-02 pela porta `ICadastroDocumentoConsulta`.

## Listas da tela — `api/financeiro/lookups` (E4-T09a0; só leitura, `ItemLookupDto { id, descricao }`, até 100 itens)

Todas aceitam `?texto=` (parte da descrição ou o id).

| Rota | Filtro | Origem (`FDocumento.cs`) |
|---|---|---|
| `GET operacoes?pagarReceber=` | `GLOOPERACAO.IDGLOTIPOOPERACAO` do tipo da ação (Pagar → Pagar; Movimento cartão → Movimento cartão; senão Receber) | `lookupOperacao_GetExtraFilter` |
| `GET tipos-documento?pagarReceber=` | `GLOTIPODOCUMENTO.IDDISPONIBILIDADE` em (Ambos, Pagar ou Receber) | `GetFiltroTipoDocumento` |
| `GET portadores` | `GLOPORTADOR` da filial do usuário | `lookupPortador` |
| `GET indices-economicos` | `GLOINDICEECONOMICO` | `lookupIndiceEconomico` |
| `GET itens-financeiros` | `FINITEMFINANCEIRO` | `gridItemFin` |
| `GET tributos` | `GLOTRIBUTO` | `gridTributo` |
| `GET comissionados` | `GLOCOMISSIONADO` da filial do usuário | `gridComissionado` |
| `GET bandeiras-cartao` | `GLOBANDEIRACARTAO` | `lookupEditBandeiraCartao` |

Já existentes e usadas pela tela: entidade (cliente, fornecedor, instituição financeira), condição de pagamento e forma de cobrança.

## Fora do E4

- Aprovação da parcela e boleto/remessa (RN-05-015/016) → **E14**.
- Remoção do documento por outro processo (`RemoverDocumento`, OP-E4-11) → **E7**.
- Movimento da parcela (liquidação, OP-E4-23) → épicos de liquidação.
