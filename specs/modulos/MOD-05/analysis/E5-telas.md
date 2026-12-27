# Análise E5-T01c — Operações das telas do caixa/banco

> **Tarefa:** E5-T01c (`legacy-operation-audit` + `legacy-validation-audit`) · **Data:** 2026-12-26 ·
> **Depende de:** E5-T01b.
> Alimenta `matriz-rtv.md#E5-telas` (`VAL-E5-63..100`), `matriz-rot.md#E5-telas` (`OP-E5-39..45`, `CALC-E5-24`).
> Todos os arquivos legados citados têm **0 commits** no repositório. As telas do `gestao.financeira` perderam os
> acentos (`U+FFFD`); os textos abaixo têm a acentuação restaurada. `FRecalculoSaldoFinanceiro` está íntegra.
> Regra de separação (decisão D3): o que garante a operação vira `VAL`/`OP` no **servidor**; o que é só de tela
> (sugestões, rótulos, travas visuais, avisos que não bloqueiam, mensagens de grade) vai para a **E5-T09**.

## 1. Telas auditadas e destino

| Tela | Linhas | Base | Papel | Destino |
| :--- | ---: | :--- | :--- | :--- |
| `aplicativo.gestao.financeira/FTransferenciaContas.cs` | 1757 | `FBaseProcesso` | Transferência entre contas: 8 ações, 2 movimentos numa transação | handler de transferência (E5-T06) + endpoint de valores padrão (E5-T07) + tela (E5-T09) |
| `aplicativo.gestao.financeira/FConciliacaoBancaria.cs` | 560 | `FBaseProcesso` | Conciliação bancária em lote | handler de conciliação em lote (E5-T06) + consulta (E5-T04) + tela |
| `aplicativo.gestao.financeira/FMovimentoCaixaBanco.cs` | 1845 | `FBaseCadastro` | Lançamento manual no caixa/banco | handlers do movimento (E5-T06) + tela |
| `aplicativo.acesso.global/FRecalculoSaldoFinanceiro.cs` | 159 | `FBaseProcesso` | Recálculo do saldo do caixa/banco | handler de recálculo (E5-T06, `OP-E5-13`) + tela |
| `aplicativo.gestao.financeira/FMovimentoRateioFinanceiro.cs` | 116 | `FMovimentoRateio` (MOD-02) | Cadastro da manutenção de rateio financeiro | porta de rateio pendente (D2, `OP-E5-32`); tela só depois do MOD-02 |

## 2. `FTransferenciaContas`

### 2.1 Ações (`AcaoTransferencia`) e tipos de conta exigidos

| Ação | Origem (conta · operação) | Destino (conta · operação) | Parâmetro da operação padrão |
| :--- | :--- | :--- | :--- |
| Transferência entre caixas | caixa `Normal` · caixa | caixa `Normal` · caixa | `OperacaoEntreCaixas` |
| Transferência entre contas | banco `Conta corrente` · banco sem investimento | banco `Conta corrente` · banco sem investimento | `OperacaoEntreBancos` |
| Depósito (caixa a banco) | caixa `Normal` · caixa | banco `Conta corrente` · banco sem investimento | `OperacaoCaixaBanco` |
| Saque (banco a caixa) | banco `Conta corrente` · banco sem investimento | caixa `Normal` · caixa | `OperacaoBancoCaixa` |
| Transferência caixa cofre | caixa `Normal` · caixa | caixa `Cofre` · caixa | `OperacaoTransferenciaCaixaCofreCaixa` |
| Transferência cofre caixa | caixa `Cofre` · caixa | caixa `Normal` · caixa | idem |
| Aplicação conta investimento | banco `Conta corrente` com investimento vinculado · banco **sem** investimento | banco `Investimento` · banco **com** investimento | `OperacaoTransferenciaContaInvestimento` |
| Resgate conta investimento | banco `Investimento` · banco **com** investimento | banco `Conta corrente` · banco sem investimento | `OperacaoTransferenciaInvestimentoConta` |

Toda conta de caixa passa também por `ValidarCaixaPeriodo` (`VAL-E3-10`) e toda conta por
`ValidarCaixaBancoUsuario` (`VAL-E3-09`). A operação do lado caixa não é conferida pela tela (o lookup só filtra
operações do tipo caixa); no servidor isso já é garantido pela `VAL-E5-08` (tipo da operação = tipo da conta).

### 2.2 Fluxo

1. **Executar** (`ExecutarTransferencia`, 297): ação obrigatória (VAL-E5-63); entre caixas proibida com período do
   domínio aberto (VAL-E5-64); data obrigatória (VAL-E5-65); data futura bloqueia nas ações de caixa (VAL-E5-66) e
   só avisa nas demais (VAL-E5-67); valor obrigatório (VAL-E5-68); contas padrão (`SetCaixaDefault`, VAL-E5-84) e
   operações padrão (`SetOperacaoDefault`, VAL-E5-85) — OP-E5-40; com rateio, reaplica os percentuais.
2. **Confirmar** (`ValidarTransferencia`, 230): campos obrigatórios dos dois movimentos; origem ≠ destino em
   caixas/contas (VAL-E5-69); histórico obrigatório (VAL-E5-70); rateio (`VAL-E5-20`, porta pendente); saldo do
   período (`VAL-E5-26`, confirmação); origem `Devedora` + `TipoTransferencia = Origem`; destino por
   `AssimilarTransferenciaDestino` (`OP-E5-07`).
3. **Gravar** (`PersistirTransferencia`, 201): uma transação; grava a origem e, só se ela deu certo, o destino;
   commit só com os dois (OP-E5-39). Uma falha em qualquer um desfaz os dois.
4. Ao trocar a conta ou a operação, a tela confere os tipos da §2.1 (VAL-E5-71..83) e sugere a conta e a operação
   do destino (resgate → conta vinculada; aplicação → conta de investimento vinculada; operação do destino pelos
   campos `IdOperacaoContaInvestimento`, `IdOperacaoBancoMovimento`, `IdOperacaoCaixaMovtoFinanceiro`,
   `IdOperacaoBancoMovtoCaixa` da operação da origem).

### 2.3 Só de tela (E5-T09)

Rótulos "Conta caixa" / "Conta banco" por ação (`GetIndexLabelCaixaBanco`); filtros dos lookups
(`GetFiltroCaixaBanco`, `GetFiltroOperacao`); aba de rateio só com `UsaClasse`/`UsaCentroCusto`/`UsaProjeto`;
o aviso de data futura (VAL-E5-67) e a confirmação do saldo (`VAL-E5-26`, texto lang12).

## 3. `FConciliacaoBancaria`

- **Filtrar** (149): conta bancária (VAL-E5-86) e data (VAL-E5-87) obrigatórias; data de bloqueio
  `"conciliação"` (VAL-E5-88); aviso de data futura (VAL-E5-89, só tela). Carrega o saldo conciliado anterior
  (`CaixaBanco.GetSaldoConciliadoAnterior`: saldo conciliado do dia anterior, 0 em erro — CALC-E5-24) e os
  movimentos **já conciliados nessa data** (filial, conta, situação `Normal`), todos marcados.
- **Adicionar** (209): valores inicial/final não negativos (VAL-E5-91); consulta dos não conciliados com os
  filtros (OP-E5-42). As mensagens de grade vazia e de seleção são só de tela (VAL-E5-92, 93).
- **Totais** (`UpdateTotalConciliacao`, 427): CALC-E5-24.
- **Confirmar** (`PersistirConciliacao`, 120): lista não vazia (VAL-E5-90); uma transação; para cada movimento da
  grade, `PersistirConciliacao(data)` (`OP-E5-04`): marcado concilia, desmarcado desconcilia (é assim que um
  movimento conciliado na data é desfeito); commit no fim, rollback em qualquer falha (OP-E5-41).

## 4. `FMovimentoCaixaBanco` — lançamento manual

- **Gravar:** antes de persistir, `ValidarValorMovto` (`VAL-E5-26`) pede confirmação quando o valor passa do saldo
  em dinheiro do período (texto lang1); depois a persistência do movimento (`OP-E5-01..03`) — OP-E5-43.
- **Travas na inclusão** (`BinderEnableChanging`, 1548): o caixa/banco só é editável se
  `EditarCaixaBancoDominioPeriodo(true)` (`OP-E2-14`) permitir (VAL-E5-96); a natureza só é editável com o
  parâmetro `PermiteAlterarNaturezaMovtoCaixaBanco` (VAL-E5-97) — sem ele vale a natureza da operação
  (`CarregarComplementoOperacao`, E5-T01a §3.2).
- **Travas na alteração:** com origem diferente de `CaixaBanco` ou transação entre filiais, nada muda; nos
  demais, só `Historico`, `Documento` e `IdEntidade` (esta só sem `LancaMovtoEntidade`) — VAL-E5-95. Situação,
  conciliação, domínio e auditoria são sempre só leitura.
- **Só de tela:** caixa/banco não vinculado ao usuário (texto lang2, VAL-E5-94 — no servidor vale `VAL-E3-09`);
  aba de rateio com `UsaClasse`/`UsaCentroCusto` (Q17); aba de cheque só para movimento de cheque emitido; data
  de conciliação visível só em banco conciliado; complemento e transação entre filiais só no carregado.

## 5. `FRecalculoSaldoFinanceiro`

Filtros: data, caixa/banco, "Todas contas caixa", "Todos contas banco". Validação (91): data futura (VAL-E5-98);
nenhum filtro de conta (VAL-E5-99); conta específica junto com "todas" (VAL-E5-100); confirmação de que pode
demorar (só tela). Chama `AcessoGlobalFactory.RecalcularSaldoFinanceiro` → `SaldoManager` → `OP-E5-13`;
sucesso: *"Processo concluído com sucesso."* (OP-E5-44).

## 6. `FMovimentoRateioFinanceiro`

Herda a tela de rateio do MOD-02; filtra `TipoManutencao = Financeiro`; a auditoria é só leitura e a aba de
complemento aparece só no registro gravado. Nenhuma regra própria: a persistência é a `OP-E5-32` (porta pendente,
D2) — OP-E5-45.

## 7. Comportamentos preservados (Regra 5)

| # | Comportamento |
| :--- | :--- |
| Q17 | A tela do lançamento manual mostra o rateio com `UsaClasse` ou `UsaCentroCusto`, sem considerar `UsaProjeto`; a da transferência considera os três. |
| Q18 | Na conciliação, desmarcar um movimento já conciliado na data e confirmar **desconcilia** o movimento. |
| Q19 | Na transferência, o destino só é gravado se a origem deu certo; os dois ficam na mesma transação. |
| Q20 | No recálculo, a data igual à de hoje é aceita (só a data futura é recusada), embora a mensagem diga "MENOR". |
| Q21 | A data futura bloqueia só nas ações de caixa (entre caixas, depósito, saque, caixa↔cofre); nas de banco é aviso. |
| Q22 | Valores padrão (E5-T04d2): no saque, as mensagens da VAL-E5-84 são por posição — sem conta na origem (banco) o texto é o do caixa 'Normal'. |
| Q23 | No caixa↔cofre, o caixa do período ou o `ContaCaixaPadrao` é sugerido sem conferir o tipo; o lookup recusa a conta errada (aviso, campo vazio). |
| Q24 | Com usuário vinculado ao caixa/banco, a aplicação nunca devolve direto a conta banco padrão (o filtro com id exige `PossuiContaVinculada` = falso); cai na 1ª conta corrente com investimento vinculado. Quando o filtro do usuário não acha a conta padrão, a conferência seguinte a aceita só pelo tipo. |
| Q25 | A operação da origem só sugere a do destino na aplicação, no resgate, no saque e no depósito; nas demais ações (e sem conta no destino) a do destino fica vazia. Na entre contas, ao escolher a conta do destino, a operação do parâmetro vai também para o destino. |
| Q26 | "A primeira conta" de `GetCaixaBancoPersistido` não tem ordem no legado; no novo, a menor conta (por id). |
| Q28 | A listagem do lançamento manual (view `VWLMOVIMENTOFINANCEIRO`) liga a situação e o processo de origem por `INNER JOIN`: um movimento sem processo de origem não aparece na lista (E5-T07a). |
| Q29 | O checkbox **Conciliado** da `FMovimentoCaixaBanco` fica editável na inclusão por um `&&` errado (linha 1555), mas a data de conciliação é sempre só leitura: marcar à mão gravaria um movimento conciliado sem data. No novo o checkbox é sempre só leitura; a conciliação vem da operação (`LancaConciliado`) ou da tela de conciliação (divergência intencional aprovada, E5-T09a). |

## 8. Dúvidas

| # | Dúvida | Proposta |
| :--- | :--- | :--- |
| DÚVIDA-E5-10 | Na transferência "entre contas", a operação padrão do destino não é preenchida (`SetOperacaoDefault` só preenche a origem). | **Decidido (usuário, 2026-12-26): manter** — o usuário escolhe a operação do destino. |
| DÚVIDA-E5-11 | As travas da alteração do lançamento manual (VAL-E5-95..97) não têm mensagem no legado (os campos só ficam bloqueados). | Recusar no servidor com mensagens novas, como no E4-T07c; textos definidos na E5-T04. |
| DÚVIDA-E5-12 | A confirmação do saldo (`VAL-E5-26`) não bloqueia no servidor. | A API de gravação recebe um indicador de confirmação: sem ele e com valor acima do saldo, devolve o saldo para a tela perguntar; com ele, grava. |
