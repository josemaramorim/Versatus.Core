# Spec Funcional: Movimento de caixa/conta — lançamento manual (FMovimentoCaixaBanco)

> **Tipo:** Spec Funcional — tarefa `E5-T09a` (MOD-05)
> **Módulo:** Gestão Financeira (`Versatus.GestaoFinanceira`)
> **Versão:** 1.0 — **aprovada pelo usuário em 2026-12-27** (com FM-B1..B3 e as propostas das DÚVIDA-FM1 e FM2)
> **Padrão de Tela:** **Padrão A — CRUD** (`FMovimentoCaixaBanco : FBaseCadastro`, rotina 30 "Movimento de caixa/conta")
> **Legado (tela):** `cliente/cliente.aplicativo/aplicativo.gestao.financeira/FMovimentoCaixaBanco.cs` (1845 l, 0 commits)
> **Legado (objeto):** `MovimentoFinanceiro.cs` — analisado em [`analysis/E5-movimento.md`](../specs/modulos/MOD-05/analysis/E5-movimento.md);
> tela em [`analysis/E5-telas.md` §4](../specs/modulos/MOD-05/analysis/E5-telas.md)
> **Contrato backend (implementado E5-T07a):** [`contracts/movimento.md`](../specs/modulos/MOD-05/contracts/movimento.md)
> **Matriz RTV:** [`matriz-rtv.md#E5`](../specs/modulos/MOD-05/matriz-rtv.md) · **ROT:** [`matriz-rot.md#E5`](../specs/modulos/MOD-05/matriz-rot.md)

---

## 1. Resumo e Objetivo

Lançamento manual de um movimento no caixa ou na conta bancária: conta, operação, data, natureza, valor,
documento, histórico e, quando a operação pede, o movimento de entidade. A lista mostra todos os movimentos
da filial (de qualquer origem) pela view `VWLMOVIMENTOFINANCEIRO`; só os de origem **Caixa/banco** são
editáveis, e mesmo assim só no histórico, documento e entidade (VAL-E5-95).

## 2. Mapeamento de Entidades e Banco de Dados

- **Tabela:** `FINMOVIMENTO` (PK `IDFINMOVIMENTO, IDGLOFILIAL`); lista pela view `VWLMOVIMENTOFINANCEIRO` (Q28).
- **DTOs (já implementados):** `MovimentoListaDto` (lista), `MovimentoDto` (detalhe, todas as colunas),
  `MovimentoEdicaoDto` (edição), `GravarMovimentoDto` (`Movimento`, `ConfirmarSaldo`, `RateioInformado`).
- **Anuláveis (tipos `?`):** `Historico`, `Documento`, `DataConciliacao`, dados de conciliação/desconciliação,
  `IdProcessoOrigem`, `IdOrigem`, `IdOrigemTransacao`, `IdProcessoOrigemTransacao`, `IdDominioPeriodo`,
  `IdEntidade`, `IdNaturezaEntidade`, `TipoEntidade`, dados de inclusão.
- **Chave na rota:** a filial vem do usuário logado (`IContextoExecucao`) → rotas só com `{id}`.

## 3. Requisitos Arquiteturais & Boas Práticas

- **Backend pronto** (E5-T04b..T07a), salvo os ajustes da §8 (FM-B1..B3).
- **Frontend:** `src/pages/Financeiro/FMovimentoCaixaBanco/` (`types.ts`, `schema.ts`, `MovimentoCadastroConfig.tsx`,
  `MovimentoEdicaoForm.tsx`, `edicao.ts`, `index.tsx`, `schema.test.ts`). Base `BaseCadastroConfig<T>` (como
  `FCaixaBanco` e `FDocumento`). Cálculo e valores padrão **nunca** no frontend: vêm de `POST movimento/edicao/*`.
- **Rota:** rotina 30 (`GLOROTINA`, `RotaWeb` NULL) → `/financeiro/movimentocaixabanco` (`MenuService.FormatRota`),
  registrada no `AppShell` como as telas do E4. Sem alterar o banco.
- **JSON:** enums como **número**.

### 3.1 Enumerações (`useEnumOptions(idPai)` — `GLOTIPOENUMERADO`)

| Campo | idPai | Valores |
|---|---|---|
| Natureza (`idNatureza`, `idNaturezaEntidade`) | 29 | 30 Credora · 31 Devedora |
| Situação (`idSituacao`) | 287 | 288 Normal · 289 Cancelado |
| Tipo entidade (`tipoEntidade`) | 4 | 5 Fornecedor · 6 Cliente · 7 Funcionário · 8 Agência · 100 Transportadora · 207 Instituição financeira · 208 Comissionado · 688 Obra · 689 Representante · 690 Outros (e os demais do enum) |

## 4. Endpoints REST usados (`contracts/movimento.md`)

| Uso na tela | Rota |
|---|---|
| Lista | `GET /api/financeiro/movimento/paginado?idCaixaBanco&dataInicial&dataFinal&situacao&natureza&texto&page&limit` |
| Abrir | `GET /api/financeiro/movimento/{id}` |
| Incluir / Alterar / Excluir | `POST /movimento` · `PUT /movimento/{id}` · `DELETE /movimento/{id}` (corpo `GravarMovimentoDto`) |
| Valores padrão (não grava) | `POST /movimento/edicao/{novo\|caixa-banco\|operacao\|natureza\|natureza-entidade\|lanca-movto-entidade}` |
| Trava do caixa na inclusão | `GET /api/financeiro/dominio-periodo/pode-editar-caixa-banco?validarBanco=true` (OP-E2-14) |
| Listas | caixa/banco (`/api/financeiro/caixa-banco/paginado`), operação (**FM-B2**), entidade por tipo (`/api/Entidade/paginado?role=…`), usuários (`/api/financeiro/lookups/usuarios`) |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Lista

| Coluna | Campo | Observação |
|---|---|---|
| Id | `idMovimentoFinanceiro` | |
| Data | `dataMovimento` | dd/MM/yyyy |
| Caixa/banco | `descricaoCaixaBanco` | |
| Natureza | `idNatureza` | Chip: Credora (verde) · Devedora (vermelho) |
| Valor | `valor` | moeda |
| Documento | `documento` | |
| Histórico | `historico` | truncado com tooltip |
| Entidade | `nomeEntidade` | |
| Origem | `descricaoProcessoOrigem` | |
| Situação | `descricaoSituacao` | Chip: Normal (azul) · Cancelado (vermelho) |

Filtros (os do endpoint): caixa/banco, data de/até, situação, natureza, texto (documento ou histórico).
Ordem: data e id (o legado não define). Q28: movimento sem processo de origem não aparece (como no legado).

### 5.2 Formulário — cabeçalho (sempre visível)

| # | Campo (legado) | Propriedade | Componente | `required` | Regra de UI (legado `FMovimentoCaixaBanco.cs`) |
|---|---|---|---|---|---|
| 1 | Caixa/banco (`lookupCaixaBanco`) | `idCaixaBanco` | `LookupField` | ✅ | **UI-M01** — inclusão: travado se `pode-editar-caixa-banco` = falso (VAL-E5-96, 1581). Ao escolher: conferência do vínculo com o usuário e do período (**FM-B3**, VAL-E5-94 / VAL-E3-10); recusada → mensagem e campo volta ao valor anterior. Trocar chama `edicao/caixa-banco` (zera a operação incompatível) |
| 2 | Operação (`lookupOperacao`) | `idOperacao` | `LookupField` (**FM-B2**) | ✅ | **UI-M02** — lista só operações do tipo da conta (caixa → caixa; banco → banco; sem conta → caixa) (1597). Trocar chama `edicao/operacao` (conciliado, histórico padrão, natureza, movimento de entidade) |
| 3 | Data (`dateEditData`) | `dataMovimento` | `DatePicker` | ✅ | novo: data sugerida pelo `edicao/novo` (`SugerirDataAtual`) |
| 4 | Natureza (`comboBoxNatureza`) | `idNatureza` | `Select` enum 29 | ✅ | **UI-M03** — inclusão: só editável com `PermiteAlterarNaturezaMovtoCaixaBanco` (VAL-E5-97, 1584). O parâmetro é de nível Perfil, ainda não suportado → **sempre somente leitura** (vale a natureza da operação). Trocar chama `edicao/natureza` |
| 5 | Valor (`calcEditValor`) | `valor` | moeda | ✅ | |
| 6 | Documento (`textEditNumeroDocumento`) | `documento` | `TextField` | — | |
| 7 | Conciliado (`checkEditConciliado`) | `conciliado` | `Checkbox` | — | **UI-M04** — ver **DÚVIDA-FM1** |
| 8 | Data conciliação (`dateDataConciliacao`) | `dataConciliacao` | `DatePicker` leitura | — | **UI-M05** — visível só quando a conta é banco com conciliação (`VerificarConciliacaoBanco`, 1742); sempre somente leitura |
| 9 | Situação (`comboBoxSituacao`) | `idSituacao` | leitura | — | sempre bloqueado |
| 10 | Id domínio período (`lookupEditDominio`) | `idDominioPeriodo` | leitura | — | sempre bloqueado |

### 5.3 Aba **Principal** (histórico e entidade)

| # | Campo | Propriedade | Componente | `required` | Regra |
|---|---|---|---|---|---|
| 11 | Histórico (`memoEditHistorico`) | `historico` | `TextField` multiline | — | preenchido pelo histórico padrão da operação |
| 12 | Lança movimento entidade (`checkGroupMovtoEntidade`) | `lancaMovtoEntidade` | `Checkbox` (grupo) | — | trocar chama `edicao/lanca-movto-entidade` (limpa a entidade) |
| 13 | Tipo entidade (`comboBoxTipoEntidade`) | `tipoEntidade` | `Select` enum 4 | ✅ com movimento de entidade (VAL-E5-13) | só com o grupo ligado |
| 14 | Natureza entidade (`comboBoxNaturezaEntidade`) | `idNaturezaEntidade` | `Select` enum 29, leitura | — | sempre somente leitura (870) |
| 15 | Entidade (`lookupEntidade`) | `idEntidade` | `LookupField` | ✅ com movimento de entidade (VAL-E5-15) | **UI-M06** — com movimento de entidade, a busca filtra pelo papel do tipo (cliente, fornecedor, funcionário, instituição financeira, agência, comissionado, obra, outros, representante, transportadora → `role` da busca de entidade, 1606/1652) |

### 5.4 Abas condicionais

| Aba | Conteúdo | Regra |
|---|---|---|
| Cheque | número, vencimento, nominal (somente leitura) | **UI-M07** — só em movimento gravado com origem **Movimento cheque emitido** (1717). Ver **DÚVIDA-FM2** |
| Rateio | — | **UI-M08** — oculta: rateio do MOD-02 não migrado (porta pendente, VAL-E5-20). No legado aparece com `UsaClasse` ou `UsaCentroCusto` (Q17) |
| Complemento | Dados inclusão (usuário, data, hora); Conciliação executada (usuário, data, hora); Desconciliação executada (usuário, data, hora); Id transação filial | **UI-M09** — só em movimento gravado (1512); o painel da transação entre filiais só com `idProcessoOrigemTransacao` = Transação filial (1792). Tudo somente leitura; nomes de usuário por `lookups/usuarios` |

### 5.5 Travas na alteração (UI-M10 — `BinderEnableChanging` 1563-1577, VAL-E5-95)

- Origem diferente de **Caixa/banco** ou transação entre filiais → **todos** os campos somente leitura (e Excluir
  fica disponível só para o servidor decidir).
- Demais casos → só **Histórico**, **Documento** e **Entidade** editáveis; a Entidade fica travada quando
  `lancaMovtoEntidade` está ligado.
- O servidor confere de novo (VAL-E5-95) e devolve `400` se algo mais mudou.

### 5.6 Gravar, confirmação do saldo e excluir

- **Gravar (UI-M11 — VAL-E5-26, `ValidarValorMovto` 1765):** `POST`/`PUT` com `ConfirmarSaldo = false`. Se a
  resposta for `400` com erro no campo `ConfirmarSaldo`, a tela mostra a mensagem devolvida (texto do legado:
  *"O valor informado ({0}) é maior que o saldo disponível ({1}) do período. Deseja efetuar realmente este
  movimento ?"*) num diálogo Sim/Não; **Sim** reenvia com `ConfirmarSaldo = true`, **Não** volta à edição.
- **Excluir:** confirmação; `DELETE` → `204`; `400` mostra a mensagem do servidor.
- Demais `400` aparecem inline no campo do erro (`errors[].campo`) ou no topo.

### 5.7 Padrões obrigatórios (skill `migrate-crud`)

`variant="outlined"` com floating label; `required` nos ✅ (Lei 10); banner "Alterações não salvas"; sem campos
fora do DTO; checklist de cobertura de propriedades.

## 6. Regras de Negócio e Matriz RTV

Fonte da verdade: backend (testes da E5-T04b..T07a). O frontend espelha só as regras de **campo**:

| ID | Regra | Mensagem (exata) | Destino frontend |
|---|---|---|---|
| VAL-E5-04 / 05 | caixa/banco e operação obrigatórios | `CaixaBancoNaoInformado` · `OperacaoNaoInformada` (textos do backend) | `required` + schema |
| VAL-E5-17 | valor não negativo | `ValorForaFaixa` | `z.number().min(0)` |
| VAL-E5-13 | com movimento de entidade: tipo da entidade | *"Para lançar movimento de entidade, deve ser informado o tipo da entidade."* | `superRefine` |
| VAL-E5-14 | idem: natureza da entidade | *"Para lançar movimento de entidade, deve ser informado a natureza da entidade."* | `superRefine` |
| VAL-E5-15 | idem: entidade (sem ponto final) | *"Para lançar movimento de entidade, deve ser informado a entidade"* | `superRefine` |
| VAL-E5-26 | valor acima do saldo do período | texto lang1 (acima) | diálogo de confirmação (UI-M11) |
| VAL-E5-94 | caixa/banco não vinculado ao usuário (só tela no legado) | *"O caixa/banco informado ({0}) não está vinculado ao usuário logado ({1})."* | mensagem ao escolher (FM-B3) |
| VAL-E5-95..97 | travas da alteração e da inclusão | textos do backend (E5-T04b2) | campos travados (UI-M01, M03, M10) + `400` inline |

Os demais `VAL-E5` (data de bloqueio, período, operação × conta, rateio e movimento de entidade pendentes) são
só do backend: a tela mostra o `400`.

## 7. Critérios de Aceite

- **C1 (Lista):** `GET` paginado com os filtros; chips de natureza e situação.
- **C2 (Novo):** abre com `edicao/novo` (data sugerida e, com FM-B1, período e caixa do período logado).
- **C3 (Valores padrão):** trocar conta, operação, natureza, natureza da entidade e "lança movimento" chama o
  `edicao/*` e aplica o movimento devolvido, sem gravar.
- **C4 (Travas):** UI-M01, M03, M05, M10 reproduzidas.
- **C5 (Confirmação do saldo):** diálogo e reenvio com `ConfirmarSaldo = true`.
- **C6 (Abas):** Cheque, Rateio e Complemento conforme UI-M07..M09.
- **C7 (Testes):** `schema.test.ts` com 1 teste por linha da §6; testes de backend para FM-B1..B3;
  `npm run build`, `npm test`, `dotnet build` e `dotnet test` verdes.

## 8. Pendências, Dúvidas e ajustes de backend

- **FM-B1 — caixa do período no movimento novo (defeito do backend, achado nesta spec):** no legado,
  `Factory.SetMovimentoPeriodo` (`servidor.factory/Factory.cs` 176-197) faz, ao instanciar o movimento, duas
  coisas: o domínio período logado **e** `IdCaixaBanco = PeriodosAbertos.RetornarIdCaixaBanco` (192-196). O
  `AplicarPeriodoNovoAsync` da E5-T06b só aplica o período, e o `edicao/novo` não aplica nenhum dos dois. Com o
  caixa travado (UI-M01) o usuário ficaria sem caixa. **Proposta:** `edicao/novo` passa a aplicar o
  `SetMovimentoPeriodo` inteiro (período e caixa do período logado), com teste; o handler de inclusão continua
  aplicando só o período (não pode sobrescrever a conta escolhida).
- **FM-B2 — lista de operações por tipo:** `lookups/operacoes` filtra por ação (Pagar/Receber/Cartão). A tela
  precisa das operações do tipo **Caixa** ou **Banco**. **Proposta:** parâmetro opcional `tipoOperacao` na mesma
  rota (sem ele, o comportamento atual), com teste.
- **FM-B3 — conferência ao escolher o caixa/banco (VAL-E5-94, VAL-E3-10):** o lookup do legado recusa a conta
  não vinculada ao usuário (texto lang2) ou com período inválido (`ValidarCaixaPeriodo`). **Proposta:** o
  `edicao/caixa-banco` faz essas duas conferências antes de trocar a conta e devolve `400` com a mensagem; a tela
  mostra e mantém o valor anterior. Na gravação o servidor já confere (VAL-E3-09).
- **DÚVIDA-FM1 — "Conciliado" na inclusão:** a trava do legado (linha 1555) escreve
  `PropertyName == "DataConciliacao" && PropertyName == "Conciliado"`, condição que nunca é verdadeira; por isso o
  checkbox **Conciliado fica editável na inclusão** (na alteração ele trava pela regra geral), enquanto a data de
  conciliação é sempre somente leitura. Marcar à mão grava o movimento conciliado sem uma data que o usuário possa
  informar. **Proposta:** somente leitura sempre (o valor vem da operação, `edicao/operacao`), registrado como
  **Q29** (divergência intencional). Alternativa: reproduzir o legado (editável na inclusão). — **RESOLVIDA (2026-12-27): somente leitura (Q29).**
- **DÚVIDA-FM2 — aba Cheque:** os dados (número, vencimento, nominal) vêm de `RetornarChequeEmitido()`, que o
  `MovimentoDto` não traz. **Proposta:** rota só-leitura `GET /movimento/{id}/cheque-emitido`, a conferir no
  legado (`MovtoFinanceiroChequeEmitido`) ao implementar. Alternativa: aba fora até o épico do cheque emitido. — **RESOLVIDA (2026-12-27): rota nova.**
- **Natureza na inclusão:** sempre somente leitura até o nível Perfil de parâmetro existir (UI-M03).
- **Rateio:** aba oculta até o MOD-02 (UI-M08). **Movimento de entidade:** a gravação com `lancaMovtoEntidade`
  continua recusada pelo servidor enquanto o módulo da entidade não migrar (porta pendente, OP-E5-17).
- **Pendências de FK (PX):** nenhuma nova — operação (PX-03), usuário (PX-10) e entidade já registradas.
