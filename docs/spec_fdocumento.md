# Spec Funcional: Documento financeiro (FDocumento)

> **Tipo:** Spec Funcional — tarefas `E4-T09a1` (consulta) e `E4-T09a2` (edição) (MOD-05)
> **Módulo:** Gestão Financeira (`Versatus.GestaoFinanceira`)
> **Versão:** 1.0 — **aprovada pelo usuário em 2026-12-25** (com as propostas das DÚVIDA-FD1 e FD2)
> **Padrão de Tela:** **Padrão A — CRUD** (`FDocumento : FBaseCadastro`) **+ ações de operação** (Cancelar, Manutenção) — reclassificado em 2026-12-25 (decisão do usuário; o "Padrão C" do `tasks.md` estava errado)
> **Legado (telas):** `cliente/cliente.aplicativo/aplicativo.gestao.financeira/` —
> `FDocumento.cs` (1980 l, rotina 44 "Documento financeiro"),
> `FDocumentoConsulta.cs` (rotina 326 "Consulta documento financeiro"),
> `FCancelaDocumentoFinanceiro.cs` (cancelamento),
> `FDocumentoManutencao.cs` (rotina 325 "Manutenção documento financeiro")
> **Legado (objetos):** `Documento.cs`, `DocumentoParcela.cs` e filhos — analisados em
> [`analysis/E4-documento.md`](../specs/modulos/MOD-05/analysis/E4-documento.md) e
> [`analysis/E4-parcela.md`](../specs/modulos/MOD-05/analysis/E4-parcela.md)
> **Contrato backend (implementado E4-T08a / T09a0):** [`contracts/documento.md`](../specs/modulos/MOD-05/contracts/documento.md)
> **Matriz RTV:** [`matriz-rtv.md#E4`](../specs/modulos/MOD-05/matriz-rtv.md) · **ROT:** [`matriz-rot.md#E4`](../specs/modulos/MOD-05/matriz-rot.md)

---

## 1. Resumo e Objetivo

Cadastro do documento financeiro a pagar, a receber ou de movimento de cartão: cabeçalho (ação,
operação, entidade, tipo/número, emissão, valor, índice, histórico), parcelas geradas pela
condição de pagamento, tributos, itens financeiros, comissionados (só a receber) e dados do
cartão (só movimento de cartão). Sobre um documento gravado, duas operações: **Cancelar parcelas**
e **Manutenção** (cobrança/boleto, número, histórico).

**Entrega em duas partes (proposta desta spec — §9):**

| Parte | Tarefa | O que o usuário vê |
|---|---|---|
| 1 — Consultar | `E4-T09a1` | Lista paginada com filtros + documento aberto **somente leitura**, com todas as abas (espelha a `FDocumentoConsulta`) |
| 2 — Editar | `E4-T09a2` | Novo / Alterar / Excluir, os valores padrão ao trocar campos (`edicao/*`), e os diálogos Cancelar e Manutenção |

## 2. Mapeamento de Entidades e Banco de Dados

- **Tabelas:** `FINDOCUMENTO` (PK `IDFINDOCUMENTO, IDGLOFILIAL`) e filhas `FINDOCUMENTOPARCELA`,
  `FINDOCUMENTOTRIBUTO`, `FINDOCTOITEMFINANCEIRO`, `FINDOCUMENTOCOMISSIONADO`, `FINDOCUMENTOCARTAO`;
  movimentos (`FINDOCUMENTOMOVTO`) só leitura. Mapa coluna → propriedade: `data-model.md` / análises E4.
- **Anuláveis (tipos `?` no DTO):** documento — `ValorLiquidado`, `ValorRevertido`, `ValorParcelado`,
  `ValorConvertido`, `ValorCancelado`, `IdOrigem`, `IdProcessoOrigem`, `Historico`, `NumeroCedente`,
  liberação e auditoria; parcela — valores liquidado/revertido/cancelado/convertido, cobrança, banco/conta,
  favorecido, aprovação. (Desde a E4-T08b, valores não informados são **gravados** como 0, como o legado.)
- **Chave na rota:** a filial vem do usuário logado (`IContextoExecucao`) → rotas só com `{id}`.

## 3. Requisitos Arquiteturais & Boas Práticas

- **Backend pronto** (E4-T05..T08b): consultas pela `ReadConnection`, operações em handlers de
  1 transação, `Result<T>` → `400 { message }`, `404` quando o documento não existe.
- **Frontend:** `src/pages/Financeiro/FDocumento/` (`types.ts`, `schema.ts`, `DocumentoCadastroConfig.tsx`,
  `index.tsx`, diálogos `CancelarDocumentoDialog.tsx` e `ManutencaoDocumentoDialog.tsx`, `schema.test.ts`).
  Base `BaseCadastroConfig<T>` (como `FCaixaBanco`). Cálculo **nunca** no frontend: valores padrão,
  parcelas, tributos e taxa vêm de `POST /documento/edicao/*` (o backend é a fonte da verdade).
- **JSON:** enums trafegam como **número** (ex.: `pagarReceber` 173 = Receber, 172 = Pagar, 1192 = Movimento cartão).

### 3.1 Enumerações (`useEnumOptions(idPai)` — `GLOTIPOENUMERADO`, conferido no banco de dev)

| Campo | idPai | Valores |
|---|---|---|
| Ação (`pagarReceber`) | 171 | 172 A Pagar · 173 A Receber · 1192 Movimento cartão |
| Situação (`idSituacao`) | 82 | 83 Aberto · 85 Liquidado · 221 Liquidado parcial · 281 Cancelado |
| Tipo registro da parcela | 222 | 223 Normal … 228 Descontado (só leitura) |
| Aplicar item financeiro (`idAplicar`) | 246 | 247 · 248 · 249 (rótulos do banco) |
| Onde aplicar (`idAplicacao`) | 250 | 251 Valor calculado · 252 Valor parcelado |
| Tipo do cartão (`tipoCartao`) | 562 | 563 Débito · 564 Crédito |
| Tipo do movimento (aba Movimento) | 253 | 254 Liquidação · 255 Estorno |

## 4. Endpoints REST usados (já implementados — `contracts/documento.md`)

| Uso na tela | Rota |
|---|---|
| Lista | `GET /api/financeiro/documento?idEntidade&pagarReceber&idSituacao&idOperacao&numeroDocumento&emissaoDe&emissaoAte&vencimentoDe&vencimentoAte&page&limit` |
| Abrir | `GET /api/financeiro/documento/{id}` (completo: parcelas, tributos, itens, comissionados, cartão) |
| Movimentos da parcela | `GET /api/financeiro/parcela/{idParcela}/movimentos` |
| Incluir / Alterar / Excluir | `POST /documento` · `PUT /documento/{id}` · `DELETE /documento/{id}` |
| Cancelar | `POST /documento/{id}/cancelar` `{ parcelas[], motivo, dataMovimento }` |
| Manutenção | `PUT /documento/{id}/manutencao` |
| Valores padrão (não grava) | `POST /documento/edicao/{acao\|operacao\|entidade\|tipo-documento\|condicao\|valor\|tributo/*\|taxa-cartao\|valor-convertido}` |
| Listas (combos) | `/api/financeiro/lookups/{operacoes\|tipos-documento\|portadores\|indices-economicos\|itens-financeiros\|tributos\|comissionados\|bandeiras-cartao}`; entidade (cliente / fornecedor / instituição financeira), condição de pagamento e forma de cobrança — endpoints já existentes |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Lista (Parte 1)

| Coluna | Campo | Observação |
|---|---|---|
| Id | `idDocumento` | |
| Ação | `pagarReceber` | Chip (A Pagar / A Receber / Mov. cartão) |
| Número | `numeroDocumento` | |
| Entidade | `idEntidade` | **DÚVIDA-FD1** (nome) |
| Operação | `idOperacao` | **DÚVIDA-FD1** (descrição) |
| Emissão | `dataEmissao` | dd/MM/yyyy |
| Valor | `valor` | moeda |
| Liquidado / Cancelado | `valorLiquidado`, `valorCancelado` | moeda |
| Situação | `idSituacao` | Chip: Aberto (azul), Liquidado parcial (amarelo), Liquidado (verde), Cancelado (vermelho) |

Filtros (mesmos do endpoint): ação, situação, operação, entidade, número, emissão de/até, vencimento de/até.

### 5.2 Formulário — cabeçalho e aba **Principal** (Parte 1 leitura · Parte 2 edição)

| # | Campo (legado) | Propriedade | Componente | `required` | Regra de UI (legado `FDocumento.cs`) |
|---|---|---|---|---|---|
| 1 | Ação (`comboBoxAcao`) | `pagarReceber` | `Select` enum 171 | ✅ | **UI-D01**: novo → ação padrão (`edicao/acao` — hoje Receber, parâmetro de Perfil pendente); trocar chama `edicao/acao` |
| 2 | Operação (`lookupOperacao`) | `idOperacao` | `Autocomplete` (`lookups/operacoes?pagarReceber`) | ✅ | **UI-D02**: lista filtrada pela ação; trocar chama `edicao/operacao` (histórico, tipo de doc., cobrança, tributos) |
| 3 | Entidade (`lookupEntidade`) | `idEntidade` | `Autocomplete` | ✅ | **UI-D03**: Receber → clientes; Pagar → fornecedores; Mov. cartão → instituições financeiras; trocar chama `edicao/entidade` |
| 4 | Tipo (`lookupTipoDoc`) | `idTipoDocumento` | `Autocomplete` (`lookups/tipos-documento?pagarReceber`) | ✅ | trocar chama `edicao/tipo-documento` |
| 5 | Número (`textEditNumero`) | `numeroDocumento` | `TextField` | ✅ se tipo **não** sequencial (VAL-E4-02) | **UI-D04**: tipo sequencial → somente leitura (`HabilitaSequencial`) |
| 6 | Emissão (`dateEditEmissao`) | `dataEmissao` | `DatePicker` | ✅ | trocar refaz as parcelas pela condição (`edicao/condicao`) |
| 7 | Valor total (`calcEditValorTotal`) | `valor` | moeda | ✅ | trocar chama `edicao/valor` (tributos, parcelas) |
| 8 | Valor parcelado (`calcEditParcelado`) | `valorParcelado` | moeda, leitura | — | sempre bloqueado |
| 9 | Índice econômico (`lookupIndiceEconomico`) | `idIndiceEconomico` | `Autocomplete` | ✅ | |
| 10 | Número cedente (`textEditNumeroCedente`) | `numeroCedente` | `TextField` | — | **UI-D05**: só habilitado com ação = Pagar |
| 11 | Histórico (`memoEditHistorico`) | `historico` | `TextField` multiline | — | |
| 12 | Situação, Valor liquidado/cancelado/revertido | `idSituacao`, … | leitura | — | sempre bloqueados |

**UI-D06 — documento bloqueado** (`binderControl_BinderEnableChanging`): em edição, todos os campos ficam
somente leitura quando o documento não é de origem própria (`idOrigem ≠ idDocumento`), não está Aberto, ou
está Aberto com parcela movimentada. Ação, operação e entidade nunca mudam depois de gravado.

### 5.3 Aba **Parcela**

- Condição de pagamento (`condicaoPagamentoEditorCondicao`, `required`), portador (`lookups/portadores`),
  forma de cobrança — trocar a condição chama `edicao/condicao` (parcelas geradas pelo backend).
- Grade: Nº, vencimento, valor, portador, forma de cobrança, situação, liquidado, cancelado, boleto.
  **UI-D07**: incluir/remover/editar parcela só se `PermiteAlterarParcela` (origem própria e, se gravado, Aberto).
- **UI-D08** (`UpdateParcelaDadosBoleto`): em documento a receber, Aberto, origem Documento e com parcela de
  boleto, mudar valor/condição/parcelas pede confirmação com o texto exato do legado (*"Este documento possui
  'BOLETO' gerado. …Confirma este procedimento ?"*); recusar desfaz a mudança.
- Parte 1: sub-aba **Movimento** da parcela selecionada (`GET parcela/{id}/movimentos`), colunas do
  `FDocumentoConsulta`: Id movto., Id origem, Tipo, Data, Valor, Vlr. movimento, Vlr. movto. convertido,
  Vlr. variação cambial, Valor convertido.

### 5.4 Abas **Tributo**, **Item financeiro**, **Comissionado**, **Movimento cartão**, **Rateio**

| Aba | Grade / campos | Regras |
|---|---|---|
| Tributo | tributo (`lookups/tributos`), base de cálculo, percentual, valor | incluir/remover/percentual/valor chamam `edicao/tributo/*`; tributo não muda depois de salvo (VAL-E4-15); classe oculta (`UsaClasse` → pendente MOD-02) |
| Item financeiro | item (`lookups/itens-financeiros`), aplicar, onde aplicar, dias, valor, aplicar comissão | sem repetição (VAL-E4-19) |
| Comissionado | comissionado (`lookups/comissionados`), percentual | **UI-D09**: aba só com ação = Receber; sem repetição (VAL-E4-22); não muda depois de salvo (VAL-E4-21); excluir só em documento Aberto |
| Movimento cartão | bandeira (`lookups/bandeiras-cartao`), nº autorização, tipo do cartão, taxa | **UI-D10**: aba só com ação = Mov. cartão; trocar a taxa chama `edicao/taxa-cartao` |
| Rateio | — | **UI-D11**: oculta — rateio do MOD-02 não migrado (porta pendente); registrado em §8 |

### 5.5 Ações (Parte 2)

- **Excluir:** confirmação; `DELETE` → `204`; `400` mostra a mensagem acumulada do legado
  (*"Este documento não pode ser excluído pelo(s) seguinte(s) motivo(s): …"*).
- **Cancelar parcelas** (diálogo, espelha `FCancelaDocumentoFinanceiro`; E4-T09a3): só documento Aberto ou Liquidado
  parcial com pendente > 0; grade das parcelas Abertas/Liquidadas parcial com seleção (Nº, vencimento, valor,
  pendente, forma de cobrança, data de cobrança, complemento); data do movimento (default hoje) e motivo;
  confirmação com o texto do legado; aviso de boleto/remessa quando houver.
- **Manutenção** (diálogo, espelha `FDocumentoManutencao`): número, cedente, histórico; por parcela, boleto,
  remessa, portador, forma de cobrança, banco/agência/conta, favorecido, complemento, à vista; itens
  financeiros. Travas no servidor (E4-T07c) e o aviso de boleto que não volta.

### 5.6 Padrões obrigatórios (skill `migrate-crud`)

`variant="outlined"` com floating label em todos os campos; `required` nos ✅ (Lei 10); banner
"Alterações não salvas" ao cancelar/fechar aba; sem campos fora do DTO; checklist de cobertura de propriedades.

## 6. Regras de Negócio e Matriz RTV

Fonte da verdade: backend (testes da E4-T05..T07c). O frontend espelha só as regras de **campo/composição**:

| ID | Regra | Mensagem (exata) | Destino frontend |
|---|---|---|---|
| VAL-E4-02 | número obrigatório se tipo não sequencial | *"Número do documento"* (obrigatório) | `required` condicional + `superRefine` |
| VAL-E4-03 | soma dos percentuais dos comissionados ≤ 100 | *"Verifique os percentuais informado para os comissionados."* | `superRefine` |
| VAL-E4-05/06/07 | cartão: bandeira, nº autorização (trim), tipo | *"Deve ser informado a bandeira do cartão."* · *"…o número de autorização do cartão."* · *"…o tipo do cartão."* | `required` + `superRefine` (só Mov. cartão) |
| VAL-E4-09 | item financeiro e taxa: os dois ou nenhum | *"O item financeiro e a taxa estão INCOMPATÍVEIS. Deve ser preenchido os 2 campos OU limpar ambos."* | `superRefine` |
| VAL-E4-17/20/23 | percentual tributo / taxa / comissionado entre 0 e 100 | *"Valor fora da faixa permitida."* | `z.number().min(0).max(100)` |
| VAL-E4-18/19/22 | tributo, item financeiro, comissionado sem repetição | *"Este tributo já foi informado."* · *"Este item financeiro já foi informado."* · *"Este comissionado já foi informado."* | `superRefine` |
| VAL-E4-27 | Σ parcelas (2 casas) = valor parcelado | *"O total de parcela(s) ({0}) está diferente do total do documento '{1}'."* | `superRefine` |
| VAL-E4-30/31 | 1ª parcela ≥ emissão; vencimentos crescentes | textos do legado (`MsgPrimeiroVencimento`, `MsgVencimentoSequencia`) | `superRefine` |
| CAN-01 | cancelamento: data do movimento | *"Deve ser informado a data do movimento do cancelamento."* | schema do diálogo |
| CAN-02 | cancelamento: motivo | *"Deve ser informado o motivo do cancelamento."* | schema do diálogo |
| CAN-03 | cancelamento: ao menos uma parcela | *"Deve ser selecionado a(s) parcela(s) a ser(em) cancelada(s)."* | schema do diálogo |

Os demais `VAL-E4` (bloqueio de data, operação × item, portador padrão, exclusão, comissão/rateio pendentes)
são só do backend: a tela mostra o `400` inline.

## 7. Critérios de Aceite

- **C1 (Lista):** `GET` paginado com os filtros; chips de ação e situação.
- **C2 (Leitura — Parte 1):** abrir mostra cabeçalho e todas as abas com os dados do `GET /{id}`; movimentos da parcela.
- **C3 (Inclusão/Alteração — Parte 2):** `POST`/`PUT` com o documento completo; `201`/`200`; `400` inline.
- **C4 (Valores padrão):** trocar ação/operação/entidade/tipo/condição/valor/tributo/taxa chama o `edicao/*` e
  aplica o documento devolvido, sem gravar.
- **C5 (Regras de tela):** UI-D01..D11 reproduzidas.
- **C6 (Obrigatoriedade):** todo ✅ com `required`; condicionais (número, cartão) acompanham a regra.
- **C7 (Ações):** Excluir, Cancelar e Manutenção com as mensagens do legado.
- **C8 (Testes):** `schema.test.ts` com 1 teste por linha da §6; `npm run build` e `npm test` verdes.

## 8. Pendências e Dúvidas

- **DÚVIDA-FD1 — nomes na lista — RESOLVIDA (2026-12-25):** `DocumentoListaDto` ganha `NomeEntidade` e
  `DescricaoOperacao`, lidos só para os ids da página (E4-T09a1).
- **DÚVIDA-FD2 — rotas:** as rotinas 44 (`FDocumento`), 325 (`FDocumentoManutencao`) e 326 (`FDocumentoConsulta`)
  estão no menu com `RotaWeb = NULL` → `/financeiro/documento`, `/financeiro/documentomanutencao`,
  `/financeiro/documentoconsulta`. Proposta: só a rota 44 abre a tela (Parte 1 leitura + Parte 2 edição); 325/326
  ficam sem tela própria (são a manutenção e a consulta dentro dela). Sem alterar o banco. — **RESOLVIDA (2026-12-25): aprovado.**
- **Série** (`IdSerieDocumento`): campo morto no legado — fora da tela.
- **Rateio:** aba oculta até o MOD-02 (UI-D11). **Classe do tributo:** oculta (`UsaClasse`).
- **Ação padrão:** Receber até o nível Perfil de parâmetro existir.
- **Cliente negativado** (`FinanceiroUtil.ShowMensagemClienteNegativado` após cancelar): fora do E4 — registrar.
- **Documento antigo** (`GlobalUtil.ShowMensagemDataDocumentoOld` ao abrir o cancelamento — aviso pelos
  `DiasBloqueioDocumentos`, só informativo): não migrado na E4-T09a3.
- **DÚVIDA-FD3 — limpar o boleto (UI-D08):** depois da confirmação, o legado chama `Parcelas.LimparDadosBoleto()`
  (nosso número, linha digitável e remessa apagados). A alteração do sistema novo (E4-T07a1) preserva os dados de
  boleto do documento gravado, então hoje a confirmação aparece mas o boleto **não** é limpo. A decidir: limpar no
  backend quando valor/condição/parcelas mudam num documento com boleto, ou manter. — **ABERTA.**

## 9. Divisão proposta da E4-T09a

| Tarefa | Branch | Commit |
|---|---|---|
| `E4-T09a1` — Parte 1 (consulta) | `feat/mod-05-e4-frontend-documento` | `feat(mod-05): tela do documento financeiro — consulta (E4-T09a1)` |
| `E4-T09a2` — Parte 2 (edição) | `feat/mod-05-e4-frontend-documento-edicao` | `feat(mod-05): tela do documento financeiro — edição (E4-T09a2)` |
| `E4-T09a3` — Parte 3 (Cancelar e Manutenção) | `feat/mod-05-e4-frontend-documento-acoes` | `feat(mod-05): tela do documento financeiro — cancelamento e manutenção (E4-T09a3)` |
