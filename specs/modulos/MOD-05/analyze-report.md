# Análise de Cobertura — MOD-05

> **Data:** 2026-09-03 | **Constituição:** v1.0 | **Escopo desta rodada:** SDD sem código
> (spec + clarify + plan + data-model + research + contracts + tasks).
>
> **Veredito parcial:** 🟡 **APROVADO PARA PLANEJAMENTO** — V1, V2, V6, V7 executados e
> sem achado CRÍTICO/ALTO. V3, V4, V5 **não executáveis nesta rodada** (dependem das
> matrizes RTV/ROT e do detalhamento de colunas, que são produzidos por épico nas tarefas
> `E?-T01` durante `/implement`).
>
> **Gate incremental por épico:** V3/V4/V5 **não** ficam represados até o fim. Assim que a
> tarefa `analysis` de um épico gera `matriz-rtv.md#E?` / `matriz-rot.md#E?`, roda-se
> `/analyze MOD-05 --epico E?` (modo incremental de `sdd-analyze §5`) e o veredito ✅ do
> épico é pré-condição para o código daquele épico entrar em `develop`. As rodadas ficam
> registradas na seção "Rodadas incrementais" abaixo.
>
> O **gate duro completo** (`sdd-analyze` modo completo) roda em `Z-T02` como
> **consolidação** — V1–V7 no módulo inteiro + verificação cross-épico — antes de qualquer
> merge final.

---

## Resumo

| Verificação | Resultado | Itens checados | Falhas |
| :--- | :--- | :--- | :--- |
| **V1** Constituição (gate §12) vs. plan/data-model/contracts/tasks | ✅ PASS | §12.1, §12.3, §12.4, §12.6 | 0 |
| **V2** Rastreabilidade spec → tasks (RN, épicos, contratos, entidades) | ✅ PASS | 20 RN, 15 épicos, 3 contratos, catálogo de 59 tabelas | 0 |
| **V3** Rastreabilidade legado → matrizes (varredura de palavras-chave) | ⏸️ ADIADA → gate incremental | — | — (roda em `/analyze --epico E?` por épico; consolida em `Z-T02`) |
| **V4** Matrizes → tasks (VAL/OP/CALC em ≥1 tarefa) | ⏸️ ADIADA → gate incremental | estrutura pronta (`Cobre:` em toda tarefa `service`/`operation`/`parity`/`frontend`) | — (idem V3) |
| **V5** Cobertura de propriedades (toda coluna com destino; NULL→anulável) | 🟡 PARCIAL → gate incremental | E-Caixa/E-Domínio/E-Documento núcleo detalhados; demais por épico | 0 (nos detalhados) |
| **V6** Cross-module e estrangulamento | ✅ PASS | 11 refs `int` lógico classificadas; estrangulamento reconciliado (CLR-10) | 0 |
| **V7** Coerência spec ↔ plan ↔ tasks; clarify sem pendência bloqueante | ✅ PASS | 15 épicos, escopo frontend, 13 CLR | 0 |

---

## V1 — Constituição (Gate §12)

| Item do gate | Resultado | Evidência |
| :--- | :--- | :--- |
| §12.1 `.csproj` novo = `net10.0` | ✅ | `plan.md §1.1` (SharedKernel, GestaoFinanceira, Tests todos `net10.0`); pacotes 10.x |
| §12.1 projeto = `Versatus.<Modulo>` | ✅ | `Versatus.GestaoFinanceira`, `Versatus.SharedKernel` |
| §12.3 `Domain/` sem DataAnnotations; Fluent API 1 arq./entidade | ✅ | `plan.md §1.2` (`Infrastructure/Mappings/`), `data-model.md` (nota reforçada: Fluent no Mapping, não na entidade), tarefas `E?-T03` |
| §12.3 Controllers sem `DbContext`/`IRepository`; sem DTO aninhado | ✅ | `contracts/README.md` (DTOs `sealed record` em `Domain/DTOs/`), tarefas `contract` |
| §12.3 sem classe `*Lista`; coleções Artigo V | ✅ | `spec.md §2.15` (41 `*Lista` eliminadas), tarefas `domain` (`List<T>` privada + `IReadOnlyList<T>`) |
| §12.2 PK `.ValueGeneratedNever()`; sem `IDENTITY` | ✅ | `data-model.md §1` + RN-05-006 + tarefas `E?-T03` |
| §12.2 comentário de origem em cada classe | ✅ | tarefas `domain` (padrão `acesso.global` `// Origem:` / `// Tabela:`) |
| §12.4 1 transação/Handler; `SaveChanges` só no Handler | ✅ | `plan.md §5` (11 operações), tarefas `operation` |
| §12.4 `GET` na ReadConnection; paginação materializada | ✅ | `contracts/README.md`, `S-T03`, tarefas `service`/`E13` |
| §12.4 cross-módulo = `int` lógico | ✅ | `dependency-graph.md §4`, `data-model.md §1` |
| §12.4 estrangulamento reconciliado | ✅ | `plan.md §4` (CLR-10 — nada a reconciliar) |
| §12.5 RTV 1 `[Fact]`/VAL; ROT 1 integração + 1 golden/OP; parity | ✅ (estrutura) | `plan.md §6`, tarefas `E?-T01` geram matrizes, tarefas `service`/`operation`/`parity` consomem |
| §12.6 branch `feat/`/`docs/`; nada em `develop` | ✅ | `tasks.md` (toda tarefa tem branch `feat/mod-05-*`); trabalho SDD em `docs/mod-05-sdd` |
| §12.6 skill nova → fonte + stub + manual | ✅ | Bloco 1 (8 skills + stubs + `MANUAL-SKILLS.md`) |
| §12.6 Log de Progresso previsto | ✅ | `Z-T03` (`/handoff`) |

**Nenhum FAIL.**

---

## V2 — Rastreabilidade descendente (spec → tasks)

- **RN-05-001..020:** todas citadas em ≥1 tarefa (`tasks.md` §"Resumo de cobertura").
  Spot-check: RN-05-001 (E1-T02, E4-T05, E6-T01); RN-05-011 (E9-T01/02/04);
  RN-05-016 (E14-T01/03/04); RN-05-020 (E1-T04, E4-T01/06, E6-T01/05).
- **Épicos `plan.md §3`:** E0(T01-04), E1(T01-04), E3(T01-08), E2(T01-07), E4(T01-10),
  E5(T01-08), E6(T01-08), E7(T01-05), E8(T01-04), E9(T01-06), E10(T01-05), E11(T01-05),
  E12(T01-05), E13(T01-03), E14(T01-07) — todos com tarefas.
- **Contratos:** `caixa-banco.md`→E3-T06; `documento.md`→E4-T08; `liquidacao.md`→E6-T07;
  demais criados na tarefa `contract` do épico.
- **Entidades (`data-model.md` catálogo):** toda tabela do catálogo tem tarefa `domain` +
  `dbcontext` no épico correspondente.

---

## V6 — Cross-module e estrangulamento

- 11 referências `int` lógico classificadas (`dependency-graph.md §4`): `IdEntidade`,
  `IdFilial`, `IdOperacao`, `IdTipoDocumento`, `IdCondicaoPagamento`, `IdIndiceEconomico`,
  `IdUsuario*`, `IdPortador`/`IdFormaCobranca`, `IdCentroCusto`/`IdClasse` (`IdFinClasse`),
  `IdBanco`, `IdOrigem`+`ProcessoOrigem`. Nenhuma navegação EF cross-projeto.
- **`FinClasse`/`FinRateio` são de `acesso.global` (MOD-02)** — confirmado (`Classe.cs`
  lá); no MOD-05 são `int` lógico.
- **Pré-requisito CLR-01:** `RateioMovtoItem`/`RateioMovto`/`ManutencaoRateio` migram no
  MOD-02 antes de `E5-T02` — marcado na abertura do épico E5 e em `plan.md §7 R-6`.
- **Estrangulamento (CLR-10):** `Servidor.Strangler/Gestao.Financeira/DTOs/` só expõe
  `EntidadeDto`/`ClienteDto`/`FornecedorDto`/`ParametroDto` (AcessoGlobal). Nenhum
  contrato financeiro. `plan.md §4` fecha o item.

---

## V7 — Coerência interna

- `spec.md §6` (14 épicos numerados) ↔ `plan.md §3` (15 passos de execução, ordem
  corrigida E3 antes de E2) ↔ `tasks.md` (fases S + E0..E14 + Z) — consistentes; a
  inversão E2/E3 está documentada em ambos (spec §6 nota + plan §3).
- Escopo de frontend (CLR-07): `spec.md §1.5` = E3, E4, E6, E9 núcleo ↔ `tasks.md` tem
  tarefa `frontend` só em E3-T07, E4-T09, E6-T08, E9-T06. ✅
- `clarify.md`: 13 CLR resolvidas, **0 pendência bloqueante** (declarado em `clarify.md`
  "Pendências remanescentes").

---

## Achados

| # | Severidade | Verificação | Descrição | Ação exigida |
| :--- | :--- | :--- | :--- | :--- |
| A-01 | **MÉDIO** | V5 | Banco de dev não contém `FINPROJECAOFLUXOCAIXA(+LACTO)` nem `FINLOGDOMINIOPERIODO` — `data-model.md` desses fica incompleto. | Tarefas `E2-T01` e `E11-T01` reconfirmam e, se ausente, solicitam dump de schema de produção **antes** do `domain` do épico. Já registrado (`plan.md §7 R-1`, `research.md §8`). |
| A-02 | **MÉDIO** | V5 | Maioria das tabelas `Fin*` vazia → golden values de cálculo sem amostra real. | Golden via execução do legado / conferência manual (`research.md §5`); DÚVIDA-R3 (base de homologação) aberta ao usuário — não bloqueia. |
| A-03 | **BAIXO** | V5 | `FINDRETITULOOPERACAO` referencia `IDFINDRETITULOCALCULO` sem tabela `FINDRETITULOCALCULO` no banco. | Classificar (enum vs. FK) na tarefa `E11-T01`. |
| A-04 | **BAIXO** | V2 | `tasks.md` usa `Cobre:` com `VAL-xx#E?`/`OP-xx#E?` que ainda não existem (criados nas tarefas `analysis`). | Esperado no SDD; `sdd-analyze` V3/V4 rodam por épico no **gate incremental** (`/analyze --epico E?`) e consolidam em `Z-T02`. |

Nenhum achado **CRÍTICO** ou **ALTO**.

---

## Rodadas incrementais (`/analyze MOD-05 --epico E?`)

Preenchida durante o `/implement`, uma linha por épico, à medida que a tarefa `analysis`
de cada épico gera suas matrizes.

| Épico | Data | Órfãs V3 | V4 OK? | V5 OK? | Veredito | Achados |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| E1 | 2026-09-08 | 0 (após correção) | ✅ | ✅ (bases abstratas — coluna por E3/E4) | ✅ **APROVADO** | 3 MÉDIO de completude de matriz, **corrigidos na rodada** (ver E1 abaixo) |
| E3 | 2026-09-09 | 0 (após correção) | ✅ (E3-T09 `parity` adicionada) | ✅ (colunas confirmadas vs. `fin_columns.txt`) | ✅ **APROVADO** | 2 MÉDIO (VAL órfã) + 1 MÉDIO (V4: faltava tarefa `parity`), **corrigidos na rodada** (ver E3 abaixo) |
| E2 | 2026-10-05 | 0 | ✅ (após correção: E2-T05 reescrita, E2-T08 `parity` adicionada) | ✅ (7 tabelas vs. `fin_columns.txt`; `FINLOGDOMINIOPERIODO` fora — D3) | ✅ **APROVADO** | 2 MÉDIO (V4), **corrigidos na rodada** (ver E2 abaixo) |
| E4 | 2026-12-23 | 0 (após correção) | ✅ (após correção: `Cobre` por ID, E4 ligado a E5/E6/E7/E8/E14) | ✅ (162 colunas de 11 tabelas vs. `fin_columns.txt` + banco; 2 colunas nunca gravadas fora — DÚVIDA-E4-9) | ✅ **APROVADO** | 4 MÉDIO, **corrigidos na rodada** (ver E4 abaixo) |
| E5 | — | — | — | — | ⏳ pendente | — |
| E6 | — | — | — | — | ⏳ pendente | — |
| E7 | — | — | — | — | ⏳ pendente | — |
| E8 | — | — | — | — | ⏳ pendente | — |
| E9 | — | — | — | — | ⏳ pendente | — |
| E10 | — | — | — | — | ⏳ pendente | — |
| E11 | — | — | — | — | ⏳ pendente | — |
| E12 | — | — | — | — | ⏳ pendente | — |
| E13 | — | — | — | — | ⏳ pendente | — |
| E14 | — | — | — | — | ⏳ pendente | — |

---

## Rodada incremental E1 — `/analyze MOD-05 --epico E1` (2026-09-08)

**Escopo:** `matriz-rtv.md#E1` (31 `VAL-E1`), `matriz-rot.md#E1` (13 `OP-E1` + 10 `CALC-E1`),
`analysis/E1-bases.md`. Classes: `DocumentoFinanceiroBase`, `OperacaoDocumentoBase`,
`ItemFinanceiroBase`, `ParcelaGeral`, `ParcelaBase`, `FormaMovInfo`, `FechamentoCaixaBase`
+ herança até `servidor.framework/ObjetoNegocio.cs`.

| Verif. | Resultado | Nota |
| :--- | :--- | :--- |
| **V1** Constituição (escopo E1) | ✅ PASS | `E1-bases.md` fixa: POCO só de dados (Art. III), Fluent API, `decimal` p/ dinheiro, `bool` simples, auditoria anulável, `IReadOnlyList<T>`, sem herança de framework (spec §3.3), comportamento em serviço (CLR-04), 1 transação/handler (Art. VII), cross-módulo por `int` (Art. VIII). Nenhum `.csproj`/código ainda — gate real de código nas tarefas E1-T02/T03. |
| **V3** legado → matrizes | ✅ PASS (após correção) | Varredura de `Validar*`/`throw`/`Executar*`/`Persistir*`/`Calcular*`/`Aplicar*`/`Atualizar*`/`Recalcular*`/`OnBefore*`/`OnAfter*` nos 7 arquivos + pai: **todas as ocorrências relevantes têm linha**. 3 lacunas de completude encontradas e corrigidas nesta rodada (ver abaixo). `throw new NotImplementedException()` em `OperacaoDocumentoBase.GetIdOrigemRateio` = stub legado, não é regra (N/A). |
| **V4** matrizes → tasks | ✅ PASS | `E1-T04` (`tipo: parity`) cobre "todas as `VAL-xx#E1`, `CALC-xx#E1`"; `E1-T03` cobre "`OP-xx` de base"; `E1-T02` cobre as `VAL` de forma/atributo. Toda `CALC-E1` está em tarefa `parity` (E1-T04). |
| **V5** cobertura de propriedades | ✅ PASS (no escopo E1) | Bases são **abstratas, sem tabela própria** — o mapa coluna↔propriedade das entidades concretas é das tarefas `E3-T01`/`E4-T01`/`E4-T02` (`data-model.md §223`). `E1-bases.md §2` lista todos os campos compartilhados por classe; nenhum descarte silencioso — colunas de boleto/remessa marcadas `[E14]` (Regra 4, justificado). |

### Achados (3 · todos MÉDIO · corrigidos nesta rodada)

| # | Sev. | Verif. | Descrição | Ação (aplicada) |
| :--- | :--- | :--- | :--- | :--- |
| E1-A01 | MÉDIO | V3 | Ganchos `virtual` vazios de `DocumentoFinanceiroBase` (`RecalcularTributoRateio`, `SetParcelasCondicaoPagto`, `CarregarComissionadoPadrao`, `CarregaItemFinanceiroOperacao`) sem linha `OP`. | Adicionada **OP-E1-12** (ganchos de extensão → E4). |
| E1-A02 | MÉDIO | V3 | `OperacaoDocumentoBase.AplicarOperacao()` / `CarregarDefault` / `CarregarPortadorDefault` / `CarregarOperacoesDefault` sem linha `OP`. | Adicionada **OP-E1-13** (carga de defaults da operação → E6/E8). |
| E1-A03 | MÉDIO | V3 | `ItemFinanceiroBase.CalcularItem` / `AplicarItemFinanceiro` / `GetValorItemFinanceiroBoleto` (entradas públicas que compõem as fórmulas) sem linha `CALC`. | Adicionada **CALC-E1-10**. |

Nenhum achado **CRÍTICO** ou **ALTO**.

### Dependências cross-épico registradas (não bloqueiam E1)

- **VAL-E1-27** (`ValidarCaixaBanco`) precisa de `CaixaBanco`/`ContaBancaria` — **E3**; teste de E1-T04 mocka a porta.
- **OP-E1-05** (`AtualizarRateio`) precisa do motor de rateio do **MOD-02** (CLR-01) → integração no **E5**.
- `Situacao` de `FechamentoCaixaBase` + `PersistirPeriodoFormaPagto` → enum/máquina de estados no **E2**.
- **VAL-E1-28** (setter linha 609 de `ParcelaBase`) — detalhe do texto a extrair no `E1-T02`.

### Veredito E1

✅ **APROVADO** — `domain`/`service`/`operation` do épico E1 (E1-T02, E1-T03, E1-T04)
liberados para entrar em `develop`. As correções (OP-E1-12/13, CALC-E1-10) já estão em
`matriz-rot.md#E1` neste mesmo commit.

---

## Rodada incremental E3 — `/analyze MOD-05 --epico E3` (2026-09-09)

**Escopo:** `matriz-rtv.md#E3` (21 `VAL-E3`, 6 `[E14]`), `matriz-rot.md#E3` (8 `OP-E3` + 7 `CALC-E3`),
`analysis/E3-caixa-banco.md`. Classes: `CaixaBanco`, `ContaBancaria`, `CaixaBancoUsuario`,
`SaldoCaixaBanco`, `SaldoRateio`, `Cobrador`, `IndiceConversor`.

| Verif. | Resultado | Nota |
| :--- | :--- | :--- |
| **V1** Constituição (escopo E3) | ✅ PASS | `E3-caixa-banco.md §2` fixa PKs compostas reais (`.ValueGeneratedNever()`), `numeric(23,8)`→`decimal` `HasPrecision(23,8)`, `smallint`→`bool`, enums E0 com `HasConversion<int>()`, cross-módulo por `int`, 1 transação/serviço. Nenhum `.csproj`/código ainda. |
| **V3** legado → matrizes | ✅ PASS (após correção) | Varredura de `Validar*`/`throw`/`Executar*`/`Persistir*`/`Calcular*` nos 7 arquivos. 2 lacunas encontradas e corrigidas: guardas do `IndiceConversor` (`ValorNulo`/`DataSemIndiceEconomico`) → **VAL-E3-20**; agência obrigatória nos setters `GeraBoleto`/`GeraRemessa`/`ProcessaRetorno` → **VAL-E3-21** `[E14]`. `IndiceConversor.GetIdOrigemRateio` inexistente (era stub em `OperacaoDocumentoBase`). |
| **V4** matrizes → tasks | ✅ PASS (após correção) | `E3-T05` cobre "todas as `VAL-xx#E3`". **Faltava tarefa `parity` para as `CALC-E3`** (V4: "toda OP de cálculo tem tarefa `parity`") → adicionada **`E3-T09 · Paridade de saldo e conversão por índice · tipo: parity`** em `tasks.md` (IDs estáveis — não renumera). VAL `[E14]` → `E14-T0x`. |
| **V5** cobertura de propriedades | ✅ PASS | Todas as colunas das 7 tabelas mapeadas em `E3-caixa-banco.md §2` (contra `legacy-schema/fin_columns.txt`). `NULL`→anulável respeitado. ~40 colunas `[E14]` de `FINCONTABANCARIA` **listadas** e delegadas ao E14 (Regra 4 — escrito e justificado). `FININDICECONVERSOR` não existe → `IndiceConversor` é serviço (confirmado). |

### Achados (3 · todos MÉDIO · corrigidos nesta rodada)

| # | Sev. | Verif. | Descrição | Ação (aplicada) |
| :--- | :--- | :--- | :--- | :--- |
| E3-A01 | MÉDIO | V3 | Guardas de `IndiceConversor.ConverterIndice`/`RetornarIndice` (`ValorNulo`, `DataSemIndiceEconomico`) sem linha `VAL`. | Adicionada **VAL-E3-20**. |
| E3-A02 | MÉDIO | V3 | Setters `GeraBoleto`/`GeraRemessa`/`ProcessaRetorno` de `ContaBancaria` exigem agência — sem linha `VAL`. | Adicionada **VAL-E3-21** `[E14]`. |
| E3-A03 | MÉDIO | V4 | Épico E3 sem tarefa `parity` para `CALC-E3-01..07` (saldos + conversão por índice). | Adicionada **`E3-T09`** (`tipo: parity`) em `tasks.md`. |

Nenhum achado **CRÍTICO** ou **ALTO**.

### Dependências cross-épico registradas (não bloqueiam E3)

- **VAL-E1-27** (`ValidarCaixaBanco` da parcela — E1) **fecha aqui** — o `[Fact]` vai para `E3-T05`.
- **VAL-E3-08 / -10** dependem da máquina de estados do período (**E2**) — teste de `E3-T05` mocka a porta.
- **`FINSALDORATEIO`** tem colunas de PK anuláveis (`IDFINCLASSE`/`IDGLOCENTROCUSTO`/`IDGLOPROJETOS`) — `DÚVIDA-E3-1`, confirmar no `E3-T03`.
- ~40 colunas `[E14]` de `FINCONTABANCARIA` + `VAL-E3-13..16, 18, 19, 21` + sequenciais de arquivo (`OP-E3-05/06`) → épico **E14**.

### Veredito E3

✅ **APROVADO** — `domain`/`dbcontext`/`service`/`parity` do épico E3 (E3-T02..E3-T09)
liberados para entrar em `develop`. As correções (VAL-E3-20/21, `E3-T09`) estão neste commit.

---

## Rodada incremental E2 — `/analyze MOD-05 --epico E2` (2026-10-05)

**Escopo:** `matriz-rtv.md#E2` (52 `VAL-E2`: 1 `[UI]`, 2 `[E9]`), `matriz-rot.md#E2` (18 `OP-E2` + 8 `CALC-E2`
+ máquina de estados do período), `analysis/E2-dominio.md`. Classes: `Dominio`, `DominioPeriodo`,
`DominioPeriodoLacto`, `DominioPeriodoFechamento(+Detalhe/+Lista)`, `DominioPeriodoFormaPagto`,
`DominioPeriodoLog`, `DominioResponsavel(+Lista)`, `DominioUsuario(+Lista)`, `DominioUtil`,
`PeriodosAbertos` + helpers de saldo do domínio (acesso.global) + 11 telas.

| Verif. | Resultado | Nota |
| :--- | :--- | :--- |
| **V1** Constituição (escopo E2) | ✅ PASS | `E2-dominio.md §2` fixa PKs compostas reais (incl. `FINDOMINIOUSUARIO` com filial em 3º), `numeric(23,8)`→`decimal`, `smallint`→`bool`, enums E0, `HORA varchar(8)`→`string`, views só leitura. §4: 1 transação por handler (Art. VII), cross-módulo por portas (Art. VIII — inclusive a **escrita** de parâmetros/perfil do MOD-02, explícita em `IParametroFinanceiroEscrita`). Nenhum código ainda. |
| **V3** legado → matrizes | ✅ PASS | Todos os 49 `throw` das classes do E2 têm linha `VAL` (`Dominio.cs` 35, `DominioPeriodoLacto.cs` 7, `DominioResponsavel.cs` 2, `DominioUsuario.cs` 4, `PeriodosAbertos.cs` 1); efeitos de setter/lista (VAL-E2-34/37) e regras de tela (VAL-E2-43..52) incluídos. Todo `Persistir*`/`Executar*`/`Efetuar*`/`Calcular*`/`Assimilar*` tem `OP`/`CALC`. Não há `FecharTesouraria` no legado (OP-E2-05 = efeito do fechamento). `DominioPeriodoLog` e `DominioPeriodoLista` = código morto (N/A, justificado). |
| **V4** matrizes → tasks | ✅ PASS (após correção) | `E2-T04` e `E2-T05` passam a listar os IDs cobertos; `OP-E2-09`, `VAL-E2-18/52` → E9; montagem (c) do OP-E2-12 → E10. 2 lacunas corrigidas (abaixo). |
| **V5** cobertura de propriedades | ✅ PASS | 98 colunas das 7 tabelas mapeadas em `E2-dominio.md §2` (contra `fin_columns.txt`/`fin_meta.txt`); FK composta de `FINDOMINIOPERIODOLANCTO` para `FINTALAOCHEQUE` e índice UNIQUE de `FINDOMINIOPERIODOFECHAMENTO` conferidos no banco. Propriedades não persistidas do legado (`Status`, `ValorInformado`, `SetarSaldoCaixaBanco`…) viram parâmetros de operação (justificado). `FINLOGDOMINIOPERIODO` ausente e sem uso → fora (D3). |

### Achados (2 · todos MÉDIO · corrigidos nesta rodada)

| # | Sev. | Verif. | Descrição | Ação (aplicada) |
| :--- | :--- | :--- | :--- | :--- |
| E2-A01 | MÉDIO | V4 | `E2-T05` previa `FecharTesourariaHandler` e `FecharCaixaHandler`, que não existem no legado, e não previa abertura/fechamento padrão nem suprimento. | `E2-T05` reescrita com os handlers reais (D2) e a lista de `OP`/`VAL` cobertas. |
| E2-A02 | MÉDIO | V4 | `CALC-E2-01..08` sem tarefa `parity` (estavam numa tarefa `operation`). | Adicionada **`E2-T08`** (`tipo: parity`) em `tasks.md` (IDs estáveis). |

Nenhum achado **CRÍTICO** ou **ALTO**.

### Decisões do usuário registradas (2026-10-05)

D1 hierarquia e obrigatórios das telas → também no backend (`VAL-E2-43..50`) · D2 tesouraria = efeito
do `FecharPeriodoHandler` · D3 `FINLOGDOMINIOPERIODO`/`DominioPeriodoLog` não migram (R-1 fechado
para o E2) · D4 movimento financeiro (E5) e cheques (E9) via portas com fake.

### Dependências cross-épico registradas (não bloqueiam o gate)

- **MOD-02 / DÚVIDA herdada do E3:** `IParametroRepository` sem filtro de filial — pré-requisito do **E2-T04**.
- **E3:** o adapter temporário `DominioFinanceiroConsulta` sai no E2-T04 (`PeriodosAbertosService`).
- **E5:** `IGeradorMovimentoPeriodo`; consumidores de `EditarCaixaBancoDominioPeriodo` (OP-E2-14).
- **E9:** `IAtualizadorChequePeriodo`, `SuprimentoChequeHandler` (OP-E2-09), VAL-E2-18/52.
- **E10:** montagem `AdtoAcerto` do OP-E2-12.

### Veredito E2

✅ **APROVADO** — `domain`/`dbcontext`/`service`/`operation`/`parity` do épico E2 (E2-T02..E2-T08)
liberados para entrar em `develop`. As correções (E2-T05, E2-T08) estão neste commit.

---

## Rodada incremental E4 — `/analyze MOD-05 --epico E4` (2026-12-23)

**Escopo:** `matriz-rtv.md#E4-documento` + `#E4-parcela` (44 `VAL-E4`: 6 `[E14]`, 1 `[E5]`, 1 fora do MOD-05),
`matriz-rot.md#E4-documento` + `#E4-parcela` (28 `OP-E4` + 25 `CALC-E4` + máquinas de estados do documento e da
parcela), `analysis/E4-documento.md`, `analysis/E4-parcela.md`, `golden/CALC-E4-doc.md`, `golden/CALC-E4-parc.md`.
Classes: `Documento`, `DocumentoTributo`(+Lista), `DoctoItemFinanceiro`(+Lista), `DocumentoCartao`,
`DocumentoComissionado`(+Lista), `DoctoCancelado`, `DoctoCanceladoParcela`(+Lista), `DocumentoManutencao`
(E4-T01) · `DocumentoParcela`, `ParcelaBaseLista` (por herança), `DocumentoParcelaLista`(+Language),
`DocumentoParcelaManutencao`, `DocumentoParcelaImage`(+Lista), `DocumentoMovto`(+Lista),
`DoctoMovtoItemFinanceiro`(+Lista) (E4-T02) — ~11.400 linhas. Escopo dividido entre T01 e T02 e gate só ao fim
do T02: decisões do usuário de 2026-12-23.

| Verif. | Resultado | Nota |
| :--- | :--- | :--- |
| **V1** Constituição (escopo E4) | ✅ PASS | PKs compostas reais (parcela e imagem com filial em 1º; movimento com a filial **do movimento**; item do movimento com 3 colunas, sem sequencial), `numeric(23,8)`/`(12,8)`/`(8,4)`/`(17,2)` → `decimal`, `smallint` → `bool`, `text`/`image`. Validações com `Result` (inclusive as que hoje o banco barra — DÚVIDA-E4-2/5). Cross-módulo por portas (§4 de `E4-documento.md`). Trigger da parcela mantida no banco, com `HasTrigger` e 1 parcela por comando (DÚVIDA-E4-6, Art. VII). Nenhum código ainda. |
| **V3** legado → matrizes | ✅ PASS (após correção) | 26 `throw` nas 22 classes — todos com linha `VAL`, exceto `Documento.cs:2074` (corrigido: `VAL-E4-44`). Métodos `Validar*`/`OnBefore*`/`Executar*`/`Persistir*`/`Cancelar*`/`Calcular*`/`Aplicar*`/`Atualizar*`/`Assimilar*`/`Remover*`/`Excluir*` cruzados com as matrizes: todos cobertos por `OP`/`CALC` (alguns pelo nome do passo dentro de uma `OP`). Mensagens de retorno sem `throw` (`RemoverDocumento`, `GetValidacao*` da `ParcelaBaseLista`, boleto) também têm `VAL`. Mensagens órfãs (não usadas) registradas e justificadas (Q10 do T01, Q15 do T02). |
| **V4** matrizes → tasks | ✅ PASS (após correção) | Toda `VAL-E4`/`OP-E4` em ≥1 tarefa: E4-T05 (consultas + RTV), E4-T07 (handlers), E5-T04, E6-T06, E7-T04, E8-T03, E14-T03, E14-T06; itens de outros módulos registrados numa nota do E4 (`VAL-E4-43`, `CALC-E4-12`, montagens de `OP-E4-16`/`24`). `CALC-E4-01..11, 13..25` na tarefa `parity` **E4-T06**. |
| **V5** cobertura de propriedades | ✅ PASS | 162 colunas de 11 tabelas mapeadas coluna a coluna (73 em `E4-documento.md §2`, 89 em `E4-parcela.md §2`) contra `fin_columns.txt`; PKs, FKs, índices, triggers, CHECKs e defaults conferidos no banco de dev (todas as 11 tabelas vazias). 2 colunas anuláveis que o legado nunca grava (`FINDOCUMENTOPARCELA.IDGLOINDICEECONOMICO`, `FINDOCUMENTOMOVTO.IDFINLIQUIDACAOESTORNO`) ficam fora do modelo — justificado (Q2/Q3, DÚVIDA-E4-9). 18 colunas de boleto/remessa da parcela marcadas `[E14]` (mapeadas, escritas só pelo E14); `FINDOCUMENTOPARCELAIMAGEM` inteira no E14. Propriedades de controle sem coluna (`Marcado`, `IndexParcela`, `ValorRateioCancelado`, `SaldoComissaoReversao`…) viram parâmetros de operação. |

### Achados (4 · todos MÉDIO · corrigidos nesta rodada)

| # | Sev. | Verif. | Descrição | Ação (aplicada) |
| :--- | :--- | :--- | :--- | :--- |
| E4-A01 | MÉDIO | V3 | `Documento.cs:2074` (`RemoverDocumentoMovimentoCartaoEstorno`) reembrulha o erro da remoção numa mensagem nova, sem linha `VAL`. | `VAL-E4-44` em `#E4-documento`; coberta pelo E7-T04 (estorno com cartão). |
| E4-A02 | MÉDIO | V3 | `OP-E4-01` citava `ExcluirComissao` sem a guarda real (documento gravado, parcelas removidas, `ValidarComissao`). | Texto do `OP-E4-01` completado. |
| E4-A03 | MÉDIO | V3/V5 | `ParcelaBaseLista` (1063 linhas, base da lista de parcelas e de 9 listas de outros módulos) não tinha linha em nenhuma matriz (o E1 auditou só `ParcelaBase`/`ParcelaGeral`). | Auditada no E4-T02 por herança (`E4-parcela.md §0, §3.3`): `VAL-E4-36, 42, 43`, `OP-E4-18..21`, `CALC-E4-17..20`. |
| E4-A04 | MÉDIO | V4 | E4-T05/T07 diziam "todas as `VAL`/`OP` do E4", mas parte delas é de outros épicos (E5, E6, E7, E8, E14) ou de outros módulos; `AprovarParcelaHandler` no E4-T07, mas a aprovação da parcela a pagar é gravada pela `AprovacaoDoctoPagarView`, que o plano já põe no E14-T06. | `Cobre` do E4-T05/T07 com os IDs; IDs do E4 acrescentados ao `Cobre` de E5-T04, E6-T06, E7-T04, E8-T03, E14-T03 e E14-T06; `AprovarParcelaHandler` saiu do E4-T07 (fica no E14-T06); nota dos itens de outros módulos. |
| E4-A05 | MÉDIO | V4 | *(achado depois do gate, no E4-T05a, 2026-12-23)* `matriz-rtv.md` (nota do E1) põe na E4-T05 os `[Fact]` de `VAL-E1-01..07, 12..26` — métodos `abstract` de `PersistenciaDocumentoBase`/`GeracaoParcelasService` que o documento implementa —, mas o `Cobre` da E4-T05 não as listava. | Decisão do usuário: `VAL-E1-01..07` na E4-T05b; `VAL-E1-12..26` numa nova **E4-T05c** (`GeracaoParcelasService` concreto da parcela do documento). `tasks.md` atualizado. |

Nenhum achado **CRÍTICO** ou **ALTO**.

### Decisões do usuário registradas (2026-12-23)

D1 escopo do E4 dividido entre T01 (documento) e T02 (parcela) · D2 gate do épico só ao fim do T02.

### Dúvidas abertas (não bloqueiam o gate — decidir no E4-T03/T07)

DÚVIDA-E4-1 `PermiteItemFinanceiroPadrao` quebrado no snapshot · E4-2 tributo repetido só na PK · E4-3 origem do
`FINDOCTOCANCELADO` vindo da tela · E4-4 `RemoverDocumentoContrato` sem chamador · E4-5 condição de pagamento 0 × FK ·
**E4-6 trigger da parcela × lote do EF** · E4-7 movimento de outra filial · E4-8 `valorCarregado` · E4-9 colunas nunca
gravadas. Cada uma tem proposta em `analysis/E4-*.md §6`.

### Dependências cross-épico registradas (não bloqueiam o gate)

- **MOD-02:** condição de pagamento (geração, vencimento, disponibilidade), data de bloqueio, histórico padrão,
  sequencial do tipo de documento, comissão, tributos, parâmetros (`RequerLiberacaoDoctoPagar`,
  `AcaoPadraoDoctoFinanceiro`, `PortadorPadrao`, `ContaBancoPadrao`, `RequerAprovacaoLiquidarDoctoPagar`) e o motor
  de rateio (**CLR-01**).
- **E5:** `VAL-E4-42`. **E6/E7:** movimento da parcela (`OP-E4-23..25`), remoção no estorno (`OP-E4-11`, `VAL-E4-44`).
  **E8:** documento pela reversão. **E12:** programação de cobrança. **E14:** boleto, remessa, imagem, aprovação.

### Veredito E4

✅ **APROVADO** — `domain`/`dbcontext`/`service`/`parity`/`operation` do épico E4 (E4-T03..E4-T10) liberados para
entrar em `develop`, com as DÚVIDA-E4-1..9 resolvidas nas tarefas indicadas. As correções estão neste commit.

## Rodada incremental E5 — `/analyze MOD-05 --epico E5` (2026-12-26)

**Escopo:** `matriz-rtv.md#E5-movimento` + `#E5-item-rateio` + `#E5-telas` (100 `VAL-E5`: 50 + 12 + 38),
`matriz-rot.md#E5-movimento` + `#E5-item-rateio` + `#E5-telas` (45 `OP-E5` + 24 `CALC-E5` + máquina de estados do
movimento), `analysis/E5-movimento.md`, `analysis/E5-item-rateio.md`, `analysis/E5-telas.md`, `golden/CALC-E5-mov.md`,
`golden/CALC-E5-rateio.md`. Classes: `MovimentoFinanceiro`(+Update, +ChequeEmitido), `formapagamentomov`(+lista), 11
`FormaMovInfo*`, `TrocoDinheiro`, motor `Saldo/*` + `SaldoCaixaHelper` (E5-T01a) · `ItemFinanceiro`,
`ItemFinanceiroOperacao`(+Lista), `AplicacaoItemFin*`, `ContraPartidaRateioDoctoFinanceiro`,
`ManutencaoRateioFinanceiro`, `MovtoFinanceiroRateio`, `SaldoRateioHelper` (E5-T01b) · telas `FTransferenciaContas`,
`FConciliacaoBancaria`, `FMovimentoCaixaBanco`, `FRecalculoSaldoFinanceiro`, `FMovimentoRateioFinanceiro` (E5-T01c) —
~16.000 linhas. Escopo dividido em T01a/T01b/T01c e gate só ao fim da T01c: decisões do usuário de 2026-12-25.

| Verif. | Resultado | Nota |
| :--- | :--- | :--- |
| **V1** Constituição (escopo E5) | ✅ PASS | PKs reais (`FINMOVIMENTO` e `FINMOVIMENTORATEIO` com filial; `FINITEMFINANCEIRO` global; `FINITEMFINANCEIROOPERACAO` de 3 colunas); sequenciais pelo `GeradorSequencialService` (movimento e rateio por filial, item global); `numeric(23,8)` → `decimal`, `smallint` → `bool`; validações com `Result`, inclusive as travas que hoje são só de tela (D3); trigger do movimento com 1 comando por linha (DÚVIDA-E5-5); SQL do recálculo compatível com SQL Server 2008; MOD-02 por porta (rateio pendente, D2). |
| **V3** legado → matrizes | ✅ PASS | 41 `throw` nas classes de servidor do escopo — todos com linha `VAL` (conferido por script contra a `matriz-rtv.md`). Todas as mensagens das 5 telas (`Mensagem.Informar` / `Mensagem.Confirmar`) têm linha `VAL` (servidor ou só tela, D3). Métodos `Validar*`/`OnBefore*`/`Executar*`/`Persistir*`/`Calcular*`/`Aplicar*`/`Assimilar*`/`Recalcular*`/`Reiniciar*` cruzados com `OP`/`CALC`. |
| **V4** matrizes → tasks | ✅ PASS (após correção) | Script: as 100 `VAL-E5`, 45 `OP-E5` e 24 `CALC-E5` aparecem em ≥1 tarefa (E5-T02..T09, E6-T04/T05, E7-T04). `CALC-E5-01..18, 23, 24` na tarefa `parity` **E5-T05**; `CALC-E5-19..22` adiadas com o motor do rateio (decisão do usuário). |
| **V5** cobertura de propriedades | ✅ PASS (após correção) | Colunas mapeadas contra o banco de dev: `FINMOVIMENTO` (31, `E5-movimento.md §2`), `FINITEMFINANCEIRO`, `FINITEMFINANCEIROOPERACAO`, `FINMOVIMENTORATEIO`, `GLOMANUTENCAORATEIO` (`E5-item-rateio.md §2`); `FINSALDOCAIXABANCO`/`FINSALDORATEIO` já mapeadas no E3. Todas vazias no banco de dev, exceto o item (6) e as operações do item (18). Nenhum campo descartado. |

### Achados (4 · todos MÉDIO · corrigidos nesta rodada)

| # | Sev. | Verif. | Descrição | Ação (aplicada) |
| :--- | :--- | :--- | :--- | :--- |
| E5-A01 | MÉDIO | V4 | O `Cobre` das E5-T04..T06 era genérico (`VAL-xx#E5`, `OP-xx#E5`, `CALC-xx#E5`), e os IDs do E5 que vão para o E6/E7 (`VAL-E5-58..61`, `OP-E5-28..31, 38`, `CALC-E5-12..18, 23`) não estavam em nenhuma tarefa desses épicos. | `Cobre` com os IDs em E5-T04, T05, T06, T07 e T09; IDs do E5 acrescentados a E6-T04, E6-T05 e E7-T04. |
| E5-A02 | MÉDIO | V4/V5 | A E5-T02 listava como entidades modelos sem tabela (`AplicacaoItemFin`, `ContraPartidaRateioDoctoFinanceiro`) e as tabelas do rateio sem dizer que ficam atrás da porta pendente. | Objetivo da E5-T02 reescrito: 3 entidades com tabela + modelos transitórios; rateio fora (D2); aplicação e contrapartida no E6/E7. |
| E5-A03 | MÉDIO | V5 | `GLOMANUTENCAORATEIO` (tabela do MOD-02 gravada por `ManutencaoRateioFinanceiro`) não estava no `data-model.md`. | Linha acrescentada, com a PK real (`IDGLOMANUTENCAORATEIO, IDGLOFILIAL`) e a porta pendente. |
| E5-A04 | MÉDIO | V7 | O endpoint de valores padrão da transferência (`OP-E5-40`) apontava para a E5-T08, que é a migration. | Corrigido para a E5-T07 (contract) em `matriz-rot.md` e `E5-telas.md`. |

Nenhum achado **CRÍTICO** ou **ALTO**.

### Decisões do usuário registradas

- **2026-12-25:** D1 análise dividida em T01a/T01b/T01c, gate só ao fim · D2 rateio do MOD-02 como porta pendente ·
  D3 regras das telas que garantem a operação vão para o servidor · D4 motor do saldo do caixa/banco no MOD-05.
- **2026-12-26:** `DÚVIDA-E5-8` — o motor do saldo do rateio (`OP-E5-36, 37`, `CALC-E5-19..22`) fica para a migração
  do rateio do MOD-02 · `DÚVIDA-E5-6` — o SQL inválido do recálculo do rateio é decidido nessa mesma tarefa.

### Dúvidas abertas (não bloqueiam o gate)

DÚVIDA-E5-1/2 troco (E5-T04) · E5-3 redução do valor sem atualizar saldo e E5-4 notação científica (golden da
E5-T05) · E5-5 trigger do movimento e E5-12 confirmação do saldo (E5-T06) · E5-7 `AplicacaoItemFinReversao` sem
consumidor (E8) · E5-9 texto de `ValorForaFaixa` e E5-11 textos das travas do lançamento manual (E5-T04) · E5-10
operação padrão do destino em "entre contas" (mantida). Cada uma tem proposta em `analysis/E5-*.md`.

### Dependências cross-épico registradas (não bloqueiam o gate)

- **MOD-02:** rateio (`RateioMovto`, `ManutencaoRateio` — **CLR-01**) e o saldo do rateio, data de bloqueio
  (`"movimento"`, `"conciliação"`), histórico padrão, classe sintética × analítica, movimento de entidade, parâmetros
  (`SugerirDataAtual`, `PermiteAlterarNaturezaMovtoCaixaBanco`, `VinculaCaixaBancoUsuario`, operações da transferência).
- **E2:** implementação de `IGeradorMovimentoPeriodo` e `EditarCaixaBancoDominioPeriodo` (`OP-E2-14`). **E3:**
  `VAL-E3-09/10`, `CALC-E3-01..04`. **E6:** aplicação do item na liquidação e o serviço de formas. **E7:**
  contrapartida do rateio no cartão. **E8:** reversão. **E9:** cheques.

### Veredito E5

✅ **APROVADO** — `domain`/`dbcontext`/`service`/`parity`/`operation`/`contract`/`frontend` do épico E5 (E5-T02..T09)
liberados para entrar em `develop`, com as dúvidas resolvidas nas tarefas indicadas. As correções estão neste commit.

---

## Veredito

🟡 **APROVADO PARA PLANEJAMENTO / `/implement`** — a camada SDD do MOD-05 (constituição,
spec, clarificação, plano, modelo de dados, pesquisa, contratos, tarefas) está completa,
consistente e conforme a constituição v1.0. Nenhum bloqueio.

⛔ **Gate incremental por épico é obrigatório** — nenhum código de um épico entra em
`develop` sem `/analyze MOD-05 --epico E?` ✅ (V3/V4/V5 no escopo `#E?`).

⛔ **O gate duro completo (modo completo, V1–V7 + cross-épico) é obrigatório em `Z-T02`** —
antes de mesclar o fecho do módulo, `sdd-analyze` deve dar veredito ✅ verde
(Artigo IX; `sdd-analyze` §5–§6).
