# Tarefas — MOD-05: Gestão Financeira

> **Versão:** 1.0 | **Data:** 2026-09-03 | **SDD etapa 4** (`sdd-tasks`)
> **Base:** [`plan.md`](./plan.md) v1.0 · [`data-model.md`](./data-model.md) ·
> [`contracts/`](./contracts/) · [`constitution.md`](../../memory/constitution.md) v1.0
>
> **Regra Git (Artigo X):** 1 tarefa = 1 branch `feat/mod-05-<slug>` a partir de `develop`
> = commits atômicos. **Nunca** commitar em `develop`/`main`. Ao concluir a branch,
> **PERGUNTAR** antes de sugerir merge. IDs estáveis — não renumerar.
>
> **Legenda `tipo`:** `setup` · `analysis` · `domain` · `dbcontext` · `service` ·
> `operation` · `contract` · `parity` · `frontend` · `migration` · `di`.
>
> **`Cobre:`** — `RN-05-NNN` da spec (existem hoje); `VAL-xx`/`OP-xx`/`CALC-xx` são
> criados na tarefa `analysis` do épico e referenciados pelas tarefas seguintes.
> `sdd-analyze` V2/V4 exige que toda `VAL-xx`/`OP-xx`/`CALC-xx` apareça em ≥1 tarefa.
>
> **Gate incremental (todas as tarefas `analysis` de épico):** o "Pronto quando" de toda
> `E?-T01` (e demais `analysis` do épico) inclui, além de gerar as matrizes: rodar
> `/analyze MOD-05 --epico E?` e obter veredito ✅ (0 órfã `VAL`/`OP`/`CALC` no escopo
> `#E?`). **Nenhuma tarefa `domain`/`service`/`operation`/`frontend` do épico entra em
> `develop` enquanto o gate incremental daquele épico estiver ⛔.** `Z-T02` é a
> consolidação final (V1–V7 no módulo inteiro + cross-épico), não a primeira passada.
>
> **`Pronto quando:`** sempre inclui `dotnet build` 0 erro/0 aviso (Lei 6) — omitido
> abaixo por brevidade quando é o único critério; matar `dotnet run` antes do build.

---

## Fase S — Setup (pré-requisito de tudo)

### S-T01 · Criar `Versatus.SharedKernel` · tipo: setup
- **Objetivo:** projeto Class Library `net10.0`, adicionado à solução, referência a `Versatus.Framework`.
- **Cria:** `src/Versatus.SharedKernel/Versatus.SharedKernel.csproj` (padrão do `Versatus.GestaoTributo.csproj`, pacotes 10.x).
- **Constituição:** Seção 0 (net10.0), Artigo XI.
- **Pronto quando:** `dotnet sln add` + `dotnet build` 0/0.
- **Branch:** `feat/mod-05-sharedkernel-project` · **Commit:** `setup(mod-05): cria projeto Versatus.SharedKernel` · **Depende de:** —

### S-T02 · Criar `Versatus.GestaoFinanceira` + estrutura de pastas · tipo: setup
- **Objetivo:** projeto `net10.0` com referências (`Framework`, `SharedKernel`, `AcessoGlobal`) e as pastas de `plan.md §1.2`.
- **Cria:** `.csproj` + pastas `Api/Controllers`, `Application/{Services,Handlers,Bases}`, `Domain/{Bases,Dominio,Bancos,Documentos,Movimentos,Liquidacao,Reversao,Cheques,Adiantamentos,DRE,Cobranca,TransacaoFilial,Consultas,Repositories,DTOs}`, `Infrastructure/{Mappings,Repositories}`, `DependencyInjection`.
- **Constituição:** Artigos III, IV.
- **Branch:** `feat/mod-05-financeira-project` · **Commit:** `setup(mod-05): cria projeto Versatus.GestaoFinanceira e estrutura` · **Depende de:** S-T01

### S-T03 · DbContexts Write/Read + RepositorioBase · tipo: dbcontext
- **Objetivo:** `GestaoFinanceiraDbContext` (Write) + `GestaoFinanceiraReadDbContext` (Read, `NoTracking`) com `ConfigureConventions` (`Properties<bool>().HaveConversion<short>()`) e `ApplyConfigurationsFromAssembly`; `GestaoFinanceiraRepositorioBase<T>` (Context=escrita, ReadContext=leitura).
- **Cria:** `Infrastructure/GestaoFinanceiraDbContext.cs`, `...ReadDbContext.cs`, `Infrastructure/Repositories/GestaoFinanceiraRepositorioBase.cs`.
- **Constituição:** Artigo VII.4 (CQRS), Artigo III.5 (bool→short).
- **Branch:** `feat/mod-05-dbcontext-base` · **Commit:** `setup(mod-05): DbContexts Write/Read e RepositorioBase` · **Depende de:** S-T02

### S-T04 · Projeto de testes + DI + registro na WebAPI · tipo: di
- **Objetivo:** `tests/Versatus.GestaoFinanceira.Tests` (`net10.0`, InMemory, xunit); `ServiceCollectionExtensions.AddGestaoFinanceira()`; registrar 2 DbContexts + `AddSharedKernel()` + `AddGestaoFinanceira()` + `AddApplicationPart(...)` no `src/Versatus.WebAPI/Program.cs`.
- **Cria:** `.Tests.csproj`, `DependencyInjection/ServiceCollectionExtensions.cs`; altera `Program.cs`.
- **Pronto quando:** `dotnet build` + `dotnet test` (0 testes) verdes; WebAPI sobe.
- **Branch:** `feat/mod-05-di-e-testes` · **Commit:** `setup(mod-05): projeto de testes, DI e registro na WebAPI` · **Depende de:** S-T03

---

## Épico E0 — `Versatus.SharedKernel` (escopo mínimo — CLR-02)

### E0-T01 · Inventário de enums financeiros · tipo: analysis
- **Objetivo:** listar todos os enums de `Projeto.Geral.Enumerado`/`.EnumeradoObjeto` usados pelo MOD-05. Para cada um: nome, membros com **valor inteiro**, e **classificação de persistência** (`research.md §2`) — `persistido` (`[TipoEnumerado(idPai)]`, valor gravado em coluna `ID*` — anotar `idPai` e a(s) coluna(s)), `não-persistido` (`EnumeradoObjeto`, sem atributo, comportamento/UI/retorno — anotar se é `[Flags]`), ou `misto`. Classificar as colunas `ID*` do `data-model.md` como enum-persistido vs. FK vs. não-enum.
- **Refs legados:** `projeto_tag_1906/Geral/{tipoenumerado.cs (persistidos), TipoEnumeradoObjeto.cs (não-persistidos), EnumDescriptor.cs}`, `Projeto.Geral.Enumerado*`; `research.md §2`.
- **Cria:** `specs/modulos/MOD-05/enums.md` — tabela com colunas: Enum · Origem legada · Membros (`nome=valor`) · Persistência (`persistido`/`não-persistido`/`misto`) · `idPai` · Coluna(s) `ID*` alvo · `[Flags]`? · Observação.
- **Cobre:** RN-05 (enums de situação/tipo), suporte a `data-model.md`.
- **Branch:** `feat/mod-05-e0-analise-enums` · **Commit:** `docs(mod-05): inventário de enums (E0-T01)` · **Depende de:** S-T01

### E0-T02 · Enums no SharedKernel · tipo: domain
- **Objetivo:** criar os enums de `enums.md` em `Versatus.SharedKernel/Enums/`, valores inteiros preservados, `[Flags]` mantido onde havia, comentário de origem (`Enumerado`/`EnumeradoObjeto` + `idPai` quando persistido). O `HasConversion<int>()` dos enums persistidos é feito no mapping da entidade que usa a coluna, no épico dono — **não** aqui.
- **Cria:** `src/Versatus.SharedKernel/Enums/*.cs`.
- **Cobre:** E0-T01.
- **Constituição:** Artigo V.5, Artigo II.6.
- **Branch:** `feat/mod-05-e0-enums` · **Commit:** `feat(mod-05): enums financeiros no SharedKernel (E0-T02)` · **Depende de:** E0-T01

### E0-T03 · Interface transversal + container de rateio · tipo: domain
- **Objetivo (escopo corrigido — CLR-05):** só `IDadosComissao` vai para `Versatus.SharedKernel` (para o futuro Faturamento consumir cálculo de comissão sem depender do MOD-05) + o container de acumulação de rateio (`RateioContainer`) e o agregador de validação (`ValidationRateioContainer`). **`IMovimentoPeriodo`, `IDadosPeriodoFormaPagto`, `IDadosRateioFinanceiro` NÃO entram aqui** — CLR-05 as coloca em `Versatus.GestaoFinanceira.Domain`; são criadas no épico dono (E2 período / E3 forma de pagto / E5 rateio), junto das entidades que as implementam. (O texto do CLR-02 que as listava no SharedKernel estava impreciso — ver nota pós-`/tasks` no `clarify.md`.)
- **Refs legados:** `Projeto.Servidor.Interface.AcessoGlobal.IDadosComissao`; `Projeto.Geral.ValidationRateioContainer`; região "Métodos para acumular rateio" de `Projeto.Servidor.ObjetosNegocio.AcessoGlobal.RateioMovto` (só o acumulador — o **motor** de rateio é do MOD-02, CLR-01).
- **Cria:** `src/Versatus.SharedKernel/Abstractions/IDadosComissao.cs`, `.../Rateio/RateioContainer.cs`, `.../Rateio/ValidationRateioContainer.cs`.
- **Cobre:** RN-05-004, RN-05-002.
- **Branch:** `feat/mod-05-e0-abstracoes` · **Commit:** `feat(mod-05): interfaces transversais e container de rateio (E0-T03)` · **Depende de:** E0-T02

### E0-T04 · Testes do SharedKernel + `AddSharedKernel()` · tipo: service
- **Objetivo:** testes de valor de enum (paridade 1:1 com o legado, com ênfase nos **persistidos** — divergência corrompe dado histórico gravado) e registro DI `AddSharedKernel()`.
- **Cria:** `tests/.../SharedKernel/EnumValoresTests.cs`, `src/Versatus.SharedKernel/DependencyInjection/ServiceCollectionExtensions.cs`.
- **Cobre:** E0-T02.
- **Pronto quando:** `dotnet test` verde.
- **Branch:** `feat/mod-05-e0-testes` · **Commit:** `test(mod-05): valores de enum do SharedKernel (E0-T04)` · **Depende de:** E0-T03

---

## Épico E1 — Bases do módulo (CLR-04: POCO abstrata + serviço)

### E1-T01 · Auditoria das bases legadas (RTV + ROT) · tipo: analysis
- **Objetivo:** rodar `legacy-validation-audit` + `legacy-operation-audit` em `DocumentoFinanceiroBase` (1303), `OperacaoDocumentoBase` (1098), `ItemFinanceiroBase` (456), `ParcelaGeral` (609), `ParcelaBase` (772), `FormaMovInfo` (146), `FechamentoCaixaBase` (448) — subindo a cadeia até `ObjectBase`. Separar **dados compartilhados** (→ POCO abstrata) de **comportamento** (→ serviço).
- **Refs legados:** os 7 arquivos + `servidor/framework/servidor.framework/ObjetoNegocio.cs`.
- **Cria:** `matriz-rtv.md#E1`, `matriz-rot.md#E1`, `specs/modulos/MOD-05/analysis/E1-bases.md`.
- **Cobre:** RN-05-001, RN-05-004, RN-05-007, RN-05-008.
- **Branch:** `feat/mod-05-e1-analise-bases` · **Commit:** `docs(mod-05): auditoria das bases legadas — RTV/ROT E1 (E1-T01)` · **Depende de:** E0-T04

### E1-T02 · POCOs abstratas de base · tipo: domain
- **Objetivo:** classes abstratas **só de dados** em `Domain/Bases/`: `DocumentoFinanceiroBase`, `ItemFinanceiroBase`, `ParcelaGeralBase`, `ParcelaBase`, `FormaMovInfoBase`, `FechamentoCaixaBase`. Sem herança de framework, sem atributos.
- **Cria:** `src/Versatus.GestaoFinanceira/Domain/Bases/*.cs`.
- **Cobre:** E1-T01; RN-05-001, RN-05-008.
- **Constituição:** Artigo III, §3.3 da spec.
- **Branch:** `feat/mod-05-e1-pocos-base` · **Commit:** `feat(mod-05): POCOs abstratas de base (E1-T02)` · **Depende de:** E1-T01

### E1-T03 · Serviços de comportamento de base · tipo: service
- **Objetivo:** serviços/handlers compartilhados em `Application/Bases/` que substituem o comportamento das bases (ex.: `RateioServiceBase`, `PersistenciaDocumentoBase`, `OperacaoDocumentoBaseHandler` abstrato). Só o esqueleto + contratos; a lógica concreta entra nos épicos que herdam.
- **Cria:** `src/Versatus.GestaoFinanceira/Application/Bases/*.cs`.
- **Cobre:** E1-T01 (OP-xx de base); RN-05-004.
- **Constituição:** Artigo VI, Artigo VII.
- **Branch:** `feat/mod-05-e1-servicos-base` · **Commit:** `feat(mod-05): serviços de comportamento de base (E1-T03)` · **Depende de:** E1-T02

### E1-T04 · Testes de base (RTV) · tipo: parity
- **Objetivo:** 1 `[Fact]` por linha `VAL-xx#E1`; testes de cálculo de base → `CALC-xx#E1` (conversão por índice).
- **Cria:** `tests/.../E1/*Tests.cs`, `golden/CALC-E1-*.csv` (origem conforme `research.md §5`).
- **Cobre:** todas as `VAL-xx#E1`, `CALC-xx#E1`.
- **Pronto quando:** `dotnet test` verde.
- **Branch:** `feat/mod-05-e1-testes` · **Commit:** `test(mod-05): RTV e paridade das bases (E1-T04)` · **Depende de:** E1-T03

---

## Épico E3 — Caixa e Banco *(executa antes do E2 — `plan.md §3`)*

### E3-T01 · Auditoria RTV/ROT + schema · tipo: analysis
- **Objetivo:** `legacy-validation-audit` + `legacy-operation-audit` em `CaixaBanco` (869), `ContaBancaria` (1704), `CaixaBancoUsuario`, `SaldoCaixaBanco`, `SaldoRateio`, `Cobrador`, `IndiceConversor`. Confirmar colunas contra `legacy-schema/fin_columns.txt`. **Marcar em `ContaBancaria` as ~40 colunas de integração (E14).**
- **Cria:** `matriz-rtv.md#E3`, `matriz-rot.md#E3`, `analysis/E3-caixa-banco.md` (mapa coluna→propriedade de cada tabela).
- **Cobre:** RN-05-005, RN-05-006, RN-05-019.
- **Branch:** `feat/mod-05-e3-analise` · **Commit:** `docs(mod-05): auditoria E3 Caixa/Banco (E3-T01)` · **Depende de:** E1-T04

### E3-T02 · Entidades de domínio E3 · tipo: domain
- **Objetivo:** `CaixaBanco`, `CaixaBancoUsuario`, `ContaBancaria` (**só o núcleo** — 12 col + auditoria; as colunas `[E14]` entram no E14 — decisão do usuário 2026-09-24), `SaldoCaixaBanco`, `SaldoRateio`, `Cobrador` como POCOs puras em `Domain/Bancos/`. Coleções de agregado = `List<T>` privada + `IReadOnlyList<T>`. `IndiceConversor` **não** vira POCO (sem tabela — `analysis/E3-caixa-banco.md §2.7`): é `ConversorIndiceService` (E3-T05/E3-T09, CALC-E3-05..07).
- **Cria:** `src/Versatus.GestaoFinanceira/Domain/Bancos/*.cs`.
- **Cobre:** E3-T01; RN-05-006.
- **Constituição:** Artigo III, Artigo V.1.
- **Branch:** `feat/mod-05-e3-entidades` · **Commit:** `feat(mod-05): entidades de Caixa/Banco (E3-T02)` · **Depende de:** E3-T01

### E3-T03 · Mappings Fluent API E3 · tipo: domain
- **Objetivo:** 1 arquivo por entidade em `Infrastructure/Mappings/`: `ToTable` (nome MAIÚSCULO real), `HasKey(new {...})` na ordem física, `HasColumnName`, `HasColumnType("text")`, `HasPrecision(23,8)`/`(17,2)`, nulidade coluna a coluna do extract, `.ValueGeneratedNever()` nas PKs. `ContaBancaria`: `HasOne<CaixaBanco>().WithOne().HasForeignKey<ContaBancaria>(x => new {x.IdCaixaBanco, x.IdFilial})`. **Atenção (núcleo E3):** 6 colunas `[E14]` NOT NULL fora da entidade (`GERABOLETO`, `GERAREMESSA`, `PROCESSARETORNO`, `BOLETOBENEFICIARIODIFERENTE`, `BOLETOSACADOAVALISTA`, `ENVIARSPED`) — garantir valor no INSERT (shadow property com default, ou equivalente) sem inventar regra; resolver `DÚVIDA-E3-1` (PK anulável de `FINSALDORATEIO`).
- **Cria:** `Infrastructure/Mappings/{CaixaBanco,CaixaBancoUsuario,ContaBancaria,SaldoCaixaBanco,SaldoRateio,Cobrador}Mapping.cs`.
- **Cobre:** E3-T01; RN-05-006.
- **Constituição:** Artigo II.1/II.5, Artigo III.2.
- **Branch:** `feat/mod-05-e3-mappings` · **Commit:** `feat(mod-05): mappings Fluent API E3 (E3-T03)` · **Depende de:** E3-T02

### E3-T04 · DbSets E3 + teste de mapeamento · tipo: dbcontext
- **Objetivo:** registrar DbSets no `GestaoFinanceiraDbContext`; teste InMemory materializa/persiste cada entidade e valida PK composta. `SaldoRateio` é **sem chave** (`HasNoKey`, `DÚVIDA-E3-1` resolvida no E3-T03): o teste só valida o modelo/consulta, não persiste. `ContaBancaria`: validar que as 6 shadow properties `[E14]` NOT NULL gravam `false` no INSERT.
- **Cria:** altera `GestaoFinanceiraDbContext.cs`; `tests/.../E3/MapeamentoE3Tests.cs`.
- **Cobre:** E3-T03.
- **Pronto quando:** `dotnet test` verde.
- **Branch:** `feat/mod-05-e3-dbcontext` · **Commit:** `feat(mod-05): DbSets e teste de mapeamento E3 (E3-T04)` · **Depende de:** E3-T03

### E3-T05 · Serviços + repositórios E3 (CRUD + RTV) · tipo: service
- **Objetivo:** `ICaixaBancoService`/`CaixaBancoService` (CRUD + usuários em lote), `IContaBancariaService` (núcleo), `ICobradorService`; repositórios CQRS; paginação materializada. 1 `[Fact]` por `VAL-xx#E3`.
- **Cria:** `Domain/Services/*`, `Domain/Repositories/*`, `Infrastructure/Repositories/*`, `tests/.../E3/*ServiceTests.cs`.
- **Cobre:** todas as `VAL-xx#E3` exceto `[E14]` e `VAL-E3-20` (→ E3-T09); `VAL-E1-27`; `OP-E3-01..05, 07`; RN-05-005, RN-05-019.
- **Decisões do usuário (2026-09-24):** (1) `ENVIARSPED` e `CPFCNPJ` promovidas a propriedades reais de `ContaBancaria` (VAL-E3-02..05/17 dependem delas — toca `Domain/Bancos/ContaBancaria.cs` e `ContaBancariaMapping.cs`); (2) VAL-E3-04/05 via porta `IInstituicaoFinanceiraConsulta` + adapter SQL só-leitura (`GLOINSTITUICAOFINANCEIRA`/`GLOENTIDADE`/`GLOENTIDADEJURIDICA`); (3) VAL-E3-08/10 via porta `IDominioFinanceiroConsulta` + adapter SQL só-leitura **temporário**, substituído no E2; (4) `VAL-E3-20` e `OP-E3-08` movidas para o **E3-T09** (mesmo código das `CALC`). VAL-E3-09 recebe o `PeriodoStatus` do chamador (`PeriodosAbertos` é E2).
- **Constituição:** Artigo IV, VI, VII.4/VII.5.
- **Branch:** `feat/mod-05-e3-servicos` · **Commit:** `feat(mod-05): serviços E3 + testes RTV (E3-T05)` · **Depende de:** E3-T04

### E3-T06 · Controllers E3 · tipo: contract
- **Objetivo:** `CaixaBancoController`, `ContaBancariaController`, `CobradorController` conforme `contracts/caixa-banco.md`; finos; `Result<T>`→`400`.
- **Cria:** `Api/Controllers/*`, `Domain/DTOs/*` (records).
- **Cobre:** `contracts/caixa-banco.md`.
- **Constituição:** Artigo IV, Regra 17.
- **Branch:** `feat/mod-05-e3-controllers` · **Commit:** `feat(mod-05): controllers E3 (E3-T06)` · **Depende de:** E3-T05

### E3-T07 · Frontend Caixa/Banco (Padrão A) · tipo: frontend
- **Objetivo:** completar `docs/spec_fcaixabanco.md` (RTV via `legacy-validation-audit` em `FCaixaBanco.cs` + `FBaseCadastro`), depois `src/pages/Financeiro/FCaixaBanco/` (types, schema, `CaixaBancoCadastroConfig.tsx` estendendo `BaseCadastroConfig<T>`, `index.tsx`) + `schema.test.ts` (Vitest) por regra RTV. Campos obrigatórios com `required` (Lei 10). Sem abas/campos de boleto/remessa/retorno (E14).
- **Cria:** `src/Versatus.Frontend/src/pages/Financeiro/FCaixaBanco/*`.
- **Cobre:** `VAL-xx#E3` visuais.
- **Decisões do usuário (2026-09-27, spec v1.1):** (1) endpoints de consulta `GET /api/financeiro/lookups/*` (agência, usuário, instituição PJ, plano contábil analítico, conta corrente) no MOD-05; (2) efeitos de setter do legado → `VAL-E3-22..26`, aplicados na tela **e** no backend (`ContaBancariaService.NormalizarAsync`); (3) rota `/financeiro/caixabanco` (rotina 29 já existente, sem alterar o banco). Também altera `types/cadastro.ts` + `useCrudListState.ts` (gancho `getExtraListParams`) e `AppShell.tsx` (rota).
- **Pronto quando:** `npm run build` + `npm test` verdes.
- **Branch:** `feat/mod-05-e3-frontend` · **Commit:** `feat(mod-05): tela Caixa/Banco React (E3-T07)` · **Depende de:** E3-T06

### E3-T08 · Migration EF Core E3 · tipo: migration
- **Objetivo:** primeira migration do `GestaoFinanceiraDbContext` cobrindo E3; validar contra o banco real (schema-first — a migration não recria tabelas, só sincroniza o modelo).
- **Cria:** `Infrastructure/Migrations/*`.
- **Decisões do usuário (2026-09-27):** (1) **baseline vazia** `BaselineE3` — `Up`/`Down` sem operações, só o snapshot do modelo E3; (2) **não registrada** no banco nesta tarefa (script conferido: só cria a tabela de histórico e insere a baseline, nenhum DDL em `FIN*`); (3) ferramenta de design no próprio módulo (`Microsoft.EntityFrameworkCore.Design` com `PrivateAssets=all` + `GestaoFinanceiraDbContextFactory`); (4) histórico próprio `__EFMigrationsHistory_GestaoFinanceira` (também configurado no `Program.cs` da WebAPI). Validação contra o banco real: 88 colunas mapeadas sem divergência de nome/tipo/nulidade; 27 colunas `[E14]` fora do modelo, todas anuláveis. **Achado:** a `InitialCreate` do AcessoGlobal faz `CreateTable` de tabelas do legado (com tipos `nvarchar`/`bit`/`datetime2`) e nunca foi aplicada (`__EFMigrationsHistory` vazia) — não serve de modelo.
- **Branch:** `feat/mod-05-e3-migration` · **Commit:** `setup(mod-05): migration inicial E3 (E3-T08)` · **Depende de:** E3-T04

### E3-T09 · Paridade de saldo e conversão por índice · tipo: parity
- **Objetivo:** `SaldoCalculadora` (Saldo/SaldoConciliado — `CALC-E3-01/02/03`), `SaldoRateio` (`CALC-E3-04`, **8 casas**) e `ConversorIndiceService` (`CALC-E3-05/06/07` — realiza o gancho `ConverterIndice` deixado em `CalculadoraItemFinanceiroBase` no E1-T03). Transcrever **sem refatorar** (Regra 5); golden tests com igualdade exata de `decimal`.
- **Cria:** `Application/Bases/ConversorIndiceService.cs`, `Domain/Services/SaldoCalculadora.cs`, `tests/.../E3/*ParityTests.cs`, `golden/CALC-E3-*.csv` (origem conforme `research.md §5`).
- **Cobre:** todas as `CALC-xx#E3` + `VAL-E3-20` (guardas do conversor) + `OP-E3-08` (consulta de saldo por data/tipo) — movidas do E3-T05 em 2026-09-24; RN-05-005, RN-05-008.
- **Decisões do usuário (2026-09-27):** (1) sem base de homologação (DÚVIDA-R3) → golden `origem=legado` gerados executando o código legado em .NET Framework 4 (`golden/legado/GeradorGoldenE3.cs`); (2) **reproduzir o legado** no arredondamento: `ArredondamentoFinanceiro` transcreve `Funcoes.Arredondar` em `double` (15 dígitos significativos + ruído do `double`), afetando também o E1. Portas `IIndiceEconomicoConsulta` / `ICalendarioConsulta` + adapters SQL só-leitura (MOD-02) e endpoint `GET …/caixa-banco/{idFilial}/{id}/saldo` (contrato). **DÚVIDA-E3-2:** lista de valores do índice incompleta (posição além do fim) era erro de índice no legado; aqui vira `DataSemIndiceEconomico`.
- **Constituição:** Artigo IX.3.
- **Branch:** `feat/mod-05-e3-paridade` · **Commit:** `test(mod-05): paridade de saldo e conversão por índice (E3-T09)` · **Depende de:** E3-T05

---

## Épico E2 — Domínio e Período

### E2-T01 · Auditoria RTV/ROT + máquina de estados · tipo: analysis
- **Objetivo:** `legacy-validation-audit` + `legacy-operation-audit` em `Dominio` (1717), `DominioPeriodo` (1017), `DominioPeriodoLacto` (823), `DominioPeriodoFechamento`(+Detalhe/+Lista), `DominioPeriodoFormaPagto`, `DominioPeriodoLog`, `DominioResponsavel`, `DominioUsuario`, `PeriodosAbertos` (551). Operações: **AbrirPeriodo**, **FecharPeriodo**, **FecharTesouraria**, **CalcularTotalFormasPagto**. Máquina de estados do período. Reconfirmar `FINLOGDOMINIOPERIODO` no banco (R-1).
- **Cria:** `matriz-rtv.md#E2`, `matriz-rot.md#E2` (+ máquina de estados), `analysis/E2-dominio.md`.
- **Cobre:** RN-05-002, RN-05-013, RN-05-019.
- **Resultado (2026-10-05):** 52 `VAL-E2`, 18 `OP-E2`, 8 `CALC-E2` + máquina de estados (`analysis/E2-dominio.md`). R-1: `FINLOGDOMINIOPERIODO` confirmada ausente; `DominioPeriodoLog` é código morto → **não migra** (decisão D3) — o dump de produção deixa de ser pré-requisito do E2. **Decisões do usuário:** D1 regras de hierarquia/obrigatórios das telas vão também ao backend (`VAL-E2-43..50`); D2 sem `FecharTesouraria` no legado → efeito do `FecharPeriodoHandler`; D4 movimento financeiro (E5) e cheques (E9) via portas.
- **Branch:** `feat/mod-05-e2-analise` · **Commit:** `docs(mod-05): auditoria E2 Domínio/Período (E2-T01)` · **Depende de:** E3-T08

### E2-T02 · Entidades + mappings E2 · tipo: domain
- **Objetivo:** POCOs em `Domain/Dominio/` (`Dominio` com FK `IdCaixaBanco`; `DominioPeriodo` com colunas de data redundantes; `DominioPeriodoFormaPagto.Hora` como `string`) + mappings Fluent API (PK composta, `smallint→bool`). Mapa de colunas: `analysis/E2-dominio.md §2` — **7 tabelas** (`FINDOMINIO`, `FINDOMINIOPERIODO`, `…LANCTO`, `…FECHAMENTO` com índice UNIQUE, `…FORMAPAGTO`, `FINDOMINIOUSUARIO`, `FINDOMINIORESPONSAVEL`) + views `VWLDOMINIOUSUARIOSUPRIMENTOSANGRIA` / `VWRESUMODOMINIOPERIODOFORMAPAGTO` (`ToView`, só leitura). `FINLOGDOMINIOPERIODO` fora (D3).
- **Cria:** `Domain/Dominio/*.cs`, `Infrastructure/Mappings/Dominio*.cs`.
- **Cobre:** E2-T01; RN-05-002.
- **Branch:** `feat/mod-05-e2-entidades` · **Commit:** `feat(mod-05): entidades e mappings E2 (E2-T02)` · **Depende de:** E2-T01

### E2-T03 · DbSets E2 + teste de mapeamento · tipo: dbcontext
- **Cria:** altera `GestaoFinanceiraDbContext`; `tests/.../E2/MapeamentoE2Tests.cs`.
- **Cobre:** E2-T02. **Branch:** `feat/mod-05-e2-dbcontext` · **Commit:** `feat(mod-05): DbSets e mapeamento E2 (E2-T03)` · **Depende de:** E2-T02

### E2-T04 · `PeriodosAbertos` + `DominioService` (CRUD + RTV) · tipo: service
- **Objetivo:** serviço de consulta `PeriodosAbertos`; CRUD de `Dominio` e cadastros filhos; 1 `[Fact]` por `VAL-xx#E2`.
- **Cria:** `Domain/Services/DominioService.cs`, `.../PeriodosAbertosService.cs`, repos, testes.
- **Cobre:** `VAL-E2-01, 07..15, 28..37, 42, 50`; `OP-E2-01, 02, 13, 14, 17, 18`; RN-05-002. (`VAL-E2-02..04` — `ValidarConfigDominio` — só são chamadas pelas operações de período → E2-T05. **`OP-E2-16`** (recálculo do saldo do domínio) **movida para o E2-T08** em 2026-10-21: é o corpo da `CALC-E2-07`, que o E2-T08 implementa no `SaldoDominioCalculadora`.) Substitui o adapter temporário `DominioFinanceiroConsulta` (E3-T05) e fornece o `PeriodoStatus` de VAL-E3-09. Parâmetros lidos com `IParametroRepository.GetParametroValorAsync(chave, idEmpresa, idFilial)` (escopo resolvido pelo tipo do parâmetro, como no legado — DÚVIDA de filial **resolvida em 2026-10-21**, branch `fix/mod-02-parametro-escopo`; nível Perfil ainda não suportado).
- **Branch:** `feat/mod-05-e2-servicos` · **Commit:** `feat(mod-05): serviços E2 + RTV (E2-T04)` · **Depende de:** E2-T03

### E2-T05 · Handlers de período (ROT) · tipo: operation
- **Objetivo:** `AbrirPeriodoHandler`, `FecharPeriodoHandler` (inclui o fechamento da tesouraria — OP-E2-05), `AbrirDominioPadraoHandler`, `FecharDominioPadraoHandler`, `SuprimentoDinheiroHandler` + `DominioPeriodoLactoService`, `DominioPeriodoFormaPagtoService` (montagens a/b) e `FechamentoPeriodoService` (carga do fechamento) — 1 transação por handler; ordem de persistência de `matriz-rot.md#E2`. Portas `IGeradorMovimentoPeriodo` (E5), `IAtualizadorChequePeriodo` (E9), `IParametroFinanceiroEscrita` e `IOperacaoCaixaConsulta` (MOD-02) testadas com fake (D4). **Corrigido no gate E2 (2026-10-05):** o legado não tem `FecharTesouraria` nem `FecharCaixa` separados (D2). Testes de integração + rollback por `OP-xx#E2`.
- **Cria:** `Application/Handlers/Periodo/*.cs`, `Application/Ports/*Periodo*.cs`, `tests/.../E2/*OperationTests.cs`.
- **Cobre:** `OP-E2-03..08, 10..12, 15`; `VAL-E2-02..06, 16, 17, 19..27, 38..41, 43..49`; RN-05-013. (`OP-E2-09`, `VAL-E2-18, 52` → E9; `CALC-xx#E2` → E2-T08.)
- **Constituição:** Artigo VII.1/VII.2/VII.3, Artigo IX.2/IX.3.
- **Implementado (2026-10-21):** handlers `AbrirPeriodo`, `FecharPeriodo` (com tesouraria), `AbrirDominioPadrao`, `FecharDominioPadrao`, `SuprimentoDinheiro` (`Application/Handlers/Periodo/`) + `DominioPeriodoLactoService`, `DominioPeriodoFormaPagtoService`, `FechamentoPeriodoService`. Portas em `Application/Ports/PortasPeriodo.cs`: `IOperacaoCaixaConsulta`, `IParametroFinanceiroEscrita`, `IResumoFormaPagtoConsulta` com adapter SQL (MOD-02/view); `IGeradorMovimentoPeriodo` (E5) e `IChequePeriodoPorta` (E9) com implementação **pendente que recusa a operação** com mensagem explícita até o épico dono. `SaldoDominioCalculadora` (CALC-E2-05/06) criado aqui porque a gravação dos lançamentos depende dele — o E2-T08 acrescenta os golden. Decisões de implementação: VAL-E2-21 e VAL-E2-05 verificadas antes das regras de tela (eram inalcançáveis pela ordem do legado); usuário do suprimento do fechamento sempre exigido (Q6); texto de `PeriodoNaoAberto` (FBase) não está no repositório — DÚVIDA.
- **Branch:** `feat/mod-05-e2-handlers` · **Commit:** `feat(mod-05): handlers de período + ROT (E2-T05)` · **Depende de:** E2-T04

### E2-T06 · Controllers E2 + `contracts/dominio-periodo.md` · tipo: contract
- **Cria:** `contracts/dominio-periodo.md`, `Api/Controllers/Dominio*Controller.cs`, DTOs.
- **Cobre:** `contracts/dominio-periodo.md`. **Branch:** `feat/mod-05-e2-controllers` · **Commit:** `feat(mod-05): contratos e controllers E2 (E2-T06)` · **Depende de:** E2-T05
- **Implementado (2026-12-23):** `DominioController` (cadastro + consultas do E2-T04) e `DominioPeriodoController` (consultas de `PeriodosAbertos`, conferência do fechamento e os 5 handlers do E2-T05, injetados por ação); DTOs em `Domain/DTOs/DominioPeriodoDtos.cs` e conversão em `Application/Services/PeriodoDtoMapper.cs`; `tests/.../E2/ControllersE2Tests.cs` (24 testes — serviço mockado no cadastro; handler real InMemory nas operações). WebAPI conferida: 19 rotas no Swagger e todos os handlers resolvidos pelo DI contra o banco de dev (chamadas que param na validação, sem gravar). Decisão do usuário: branch a partir de `develop`, **sem** o endpoint de recálculo (OP-E2-16), que depende do E2-T08 (PR #41) e fica pendente no contrato. Pendente: validar o rollback contra o SQL Server (o banco de dev não tem domínio padrão nem perfil de domínio configurados).

### E2-T07 · Migration E2 · tipo: migration
- **Branch:** `feat/mod-05-e2-migration` · **Commit:** `setup(mod-05): migration E2 (E2-T07)` · **Depende de:** E2-T03
- **Implementado (2026-12-23):** baseline **vazia** `BaselineE2` (mesmas decisões do E3-T08: só snapshot, não registrada no banco, histórico `__EFMigrationsHistory_GestaoFinanceira`). O EF geraria só as 7 tabelas do E2 (+ 10 índices e a FK do ciclo `FINDOMINIO` ↔ `FINDOMINIOPERIODO`); nenhuma operação sobre o E3; views (`ToView`) não geram operação. DDL gerado conferido contra `INFORMATION_SCHEMA`: **98 colunas, sem divergência** de nome/tipo/nulidade e sem coluna fora do modelo. Script idempotente: só cria a tabela de histórico e insere as 2 baselines. `tests/.../E2/MigrationBaselineE2Tests.cs` (baseline vazia, ordem após a E3, snapshot com 7 tabelas + 2 views, sem mudança de modelo pendente); `MigrationBaselineE3Tests` passa a exigir "contém" as 6 tabelas do E3 (o snapshot é compartilhado).

### E2-T08 · Paridade do fechamento e do saldo do domínio · tipo: parity
- **Objetivo:** golden tests de `CALC-E2-01..08` (totais do fechamento **sem arredondamento** — Q1, resumo por forma, `Diferenca`, contagem do detalhe, saldo do domínio por lançamento/forma/recálculo, valores dos lançamentos). Transcrever sem refatorar (Regra 5); igualdade exata de `decimal`. Golden `origem=legado` executando o código legado em .NET Framework 4 (padrão do E3-T09 — DÚVIDA-R3).
- **Cria:** golden de `FechamentoPeriodoService` (CALC-E2-01..03) e de `SaldoDominioCalculadora` (CALC-E2-05/06 — classe criada no E2-T05), recálculo do saldo (CALC-E2-07, OP-E2-16), `tests/.../E2/*ParityTests.cs`, `golden/CALC-E2-*.csv`, `golden/legado/GeradorGoldenE2.cs`.
- **Cobre:** todas as `CALC-xx#E2` + `OP-E2-16` (movida do E2-T04 em 2026-10-21); RN-05-005, RN-05-013.
- **Constituição:** Artigo IX.3.
- **Adicionada no gate E2 (2026-10-05)** — V4: toda `CALC` precisa de tarefa `parity`.
- **Implementado (2026-10-21):** `GeradorGoldenE2.cs` (cópia literal do legado, compilado com `csc.exe` do .NET Framework 4) → 8 CSV / 72 casos, sem divergência; `FechamentoParityTests`, `SaldoDominioParityTests`, `LanctoPeriodoParityTests`. Código novo: `FechamentoPeriodoService.CalcularTotalDetalhe` (CALC-E2-04) e `CalcularForma`, `SaldoDominioCalculadora.Recalcular` (CALC-E2-07), `LanctoPeriodoCalculadora` (CALC-E2-08, agora usada pelos handlers) e `SaldoDominioService.RecalcularAsync` (OP-E2-16) com a porta `IRecalculoSaldoDominioConsulta` (adapter SQL com as 3 consultas do legado; SUM nulo vira 0 — no legado quebrava).
- **Branch:** `feat/mod-05-e2-paridade` · **Commit:** `test(mod-05): paridade do fechamento e saldo do domínio (E2-T08)` · **Depende de:** E2-T04

---

## Épico E4 — Documento e Parcela

### E4-T01 · Análise de `Documento.cs` (2803) · tipo: analysis
- **Objetivo:** leitura integral + `legacy-validation-audit` + `legacy-operation-audit` + `legacy-calc-parity`. Cobrir `ExecutarPersistir`, `ExecutarExcluir`, `AplicarRateioTributos`, `ValidarOperacao`, `PersistirRateio`, geração de parcelas pela condição de pagamento.
- **Escopo (decisão do usuário, 2026-12-23):** `Documento.cs` + os filhos do documento que ele orquestra — `DocumentoTributo`(+`Lista`), `DoctoItemFinanceiro`(+`Lista`), `DocumentoCartao`, `DocumentoComissionado`(+`Lista`), `DoctoCancelado`, `DoctoCanceladoParcela`(+`Lista`), `DocumentoManutencao`. Gate do épico só ao fim do E4-T02.
- **Cria:** `analysis/E4-documento.md`, `matriz-rtv.md#E4-documento`, `matriz-rot.md#E4-documento`, `golden/CALC-E4-doc.md`.
- **Cobre:** RN-05-001, RN-05-007, RN-05-008, RN-05-015, RN-05-020.
- **Branch:** `feat/mod-05-e4-analise-documento` · **Commit:** `docs(mod-05): análise de Documento.cs (E4-T01)` · **Depende de:** E2-T07
- **Implementado (2026-12-23):** `VAL-E4-01..26`, `OP-E4-01..16` + máquina de estados da situação, `CALC-E4-01..12` (fichas em `golden/CALC-E4-doc.md`; valores no E4-T06). DÚVIDA-E4-1..5 em `analysis/E4-documento.md §6`.

### E4-T02 · Análise de `DocumentoParcela.cs` (2111) · tipo: analysis
- **Objetivo:** idem para a parcela (título): situação, prazo, portador, item financeiro acumulado, colunas de boleto (marcar E14). PK com **filial 1º**.
- **Escopo (decisão do usuário, 2026-12-23):** `DocumentoParcela.cs` + `DocumentoParcelaLista`, `DocumentoParcelaManutencao`, `DocumentoParcelaImage`, `DocumentoMovto`, `DoctoMovtoItemFinanceiro`. Continua a numeração em `VAL-E4-27` / `OP-E4-17` / `CALC-E4-13`. **Ao final:** `/analyze MOD-05 --epico E4` (épico inteiro).
- **Cria:** `analysis/E4-parcela.md`, `matriz-rtv.md#E4-parcela`, `matriz-rot.md#E4-parcela`, `golden/CALC-E4-parc.md`.
- **Cobre:** RN-05-001, RN-05-020.
- **Branch:** `feat/mod-05-e4-analise-parcela` · **Commit:** `docs(mod-05): análise de DocumentoParcela.cs (E4-T02)` · **Depende de:** E4-T01
- **Implementado (2026-12-23):** `VAL-E4-27..43`, `OP-E4-17..28` + máquina de estados da parcela, `CALC-E4-13..25` (fichas em `golden/CALC-E4-parc.md`). **`ParcelaBaseLista` (1063) incluída por herança** — não coberta no E1; métodos marcados por dono (`E4-parcela.md §3.3`). Achado: trigger `TRGFINDOCUMENTOPARCELA` (estatística do cliente, 1 linha por comando — DÚVIDA-E4-6). DÚVIDA-E4-6..9 em `E4-parcela.md §6`.

### E4-T03 · Entidades + mappings E4 · tipo: domain
- **Objetivo:** `Documento` (agregado: `DocumentoParcela[]`, `DocumentoMovto[]`, `DoctoItemFinanceiro[]`, `DocumentoTributo[]`, `DocumentoComissionado[]`, `DocumentoCartao?`), `DoctoCancelado`(+Parcela), `DoctoMovtoItemFinanceiro` — POCOs + mappings (PK composta variável, `numeric(23,8)`, `text` em `HISTORICO`, nulidade não-uniforme de auditoria).
- **Cria:** `Domain/Documentos/*.cs`, `Infrastructure/Mappings/*.cs`.
- **Cobre:** E4-T01, E4-T02; RN-05-006.
- **Atenção (E4-T02):** `FINDOCUMENTOPARCELA` tem trigger → `ToTable(t => t.HasTrigger("TRGFINDOCUMENTOPARCELA"))` e parcelas gravadas uma por comando (DÚVIDA-E4-6); `IDGLOINDICEECONOMICO` da parcela e `IDFINLIQUIDACAOESTORNO` do movimento não são gravadas pelo legado (DÚVIDA-E4-9, Q3); `FINDOCUMENTOPARCELAIMAGEM` fica para o E14; PK do movimento usa a filial **do movimento**.
- **Implementado (2026-12-23):** 9 POCOs em `Domain/Documentos/` (o agregado vai `Documento` → `Parcelas` → `Movimentos` → `ItensFinanceiros`, porque a FK do movimento é para a parcela; `DoctoCancelado` é raiz própria) e 10 mappings. Modelo conferido contra `fin_columns.txt`: 157 colunas sem divergência, PKs e FKs internas iguais às do banco. Decisões do usuário: (1) `IDGLOINDICEECONOMICO` da parcela e `IDFINLIQUIDACAOESTORNO` do movimento **não mapeadas** (DÚVIDA-E4-9 resolvida); (2) forma de gravar uma parcela por comando fica para o **E4-T07** (só `HasTrigger` aqui); (3) 9 propriedades das bases do E1 viraram anuláveis porque as colunas aceitam NULL (`DocumentoFinanceiroBase.IdOrigem/IdProcessoOrigem/ValorConvertido`, `ParcelaGeralBase.IdCobrador/IdBanco/AVista/ValorCancelado`, `ItemFinanceiroBase.Dias/AplicarComissao`); (4) a **baseline vazia `BaselineE4` foi antecipada** da E4-T10 para cá, senão o teste guarda `HasPendingModelChanges` do E2 ficaria vermelho até a T10.
- **Branch:** `feat/mod-05-e4-entidades` · **Commit:** `feat(mod-05): entidades e mappings E4 (E4-T03)` · **Depende de:** E4-T02

### E4-T04 · DbSets E4 + teste de mapeamento · tipo: dbcontext
- **Cobre:** E4-T03. **Branch:** `feat/mod-05-e4-dbcontext` · **Commit:** `feat(mod-05): DbSets e mapeamento E4 (E4-T04)` · **Depende de:** E4-T03

### E4-T05a · `DocumentoService` (consulta) + validações de domínio · tipo: service
- **Divisão (decisão do usuário, 2026-12-23):** a E4-T05 original foi dividida em T05a (sem dependência externa) e T05b (portas e adapters).
- **Objetivo:** consultas paginadas de documento e parcela (`contracts/documento.md`), detalhe completo com `Include` (`DocumentoService`, `DocumentoRepository`) e as validações que só dependem do documento (`DocumentoValidador`, puro); 1 `[Fact]` por `VAL-xx`. A checagem da data de bloqueio (VAL-E4-28/29) entra como função no `ValidarParcelas`, para a T05b só ligar a porta.
- **Cobre:** `VAL-E4-03, 10, 11, 12, 15, 17..23, 27, 30, 31` (`VAL-E4-10..12` também nos handlers do E4-T07); `OP-E4-27`; RN-05-001. **Branch:** `feat/mod-05-e4-servico-consulta` · **Commit:** `feat(mod-05): consultas de documento/parcela + RTV (E4-T05a)` · **Depende de:** E4-T04
- **Implementado (2026-12-23):** mensagens com o prefixo da exceção que o legado usa (`ValorInvalidoException` = "Valor inválido.\r\n"; `DocumentoFinanceiroValidar` = "Erro ao gerar documento financeiro:\r\n"). DÚVIDA-E4-2 resolvida: tributo repetido validado antes de gravar (VAL-E4-18).

### E4-T05b · Portas cross-módulo + validações dependentes · tipo: service
- **Objetivo:** portas e adapters das validações que dependem de dados de fora, seguindo a política do E2 (decisão do usuário, 2026-12-23): leitura simples do MOD-02 e dos cadastros do MOD-05 → adapter SQL só-leitura (data de bloqueio `DiasBloqueioDocumentos`, tipo de documento sequencial, entidade instituição financeira, portador padrão do cliente/parâmetro `PortadorPadrao`, item financeiro da taxa do cartão, disponibilidade da condição de pagamento, operações do item financeiro); regra do MOD-02 ainda não migrada → porta pendente que recusa só quando a regra se aplica (rateio por classe — VAL-E4-13/16; comissão fechada — VAL-E4-24). OP-E4-08 com a regra da DÚVIDA-E4-1 resolvida: carrega os itens padrão quando o documento é a receber, com entidade, e o cliente usa item financeiro padrão.
- **Cobre:** `VAL-E4-01, 02, 04..09, 13, 14, 16, 24, 28, 29, 32, 33, 36`; `VAL-E1-01..07` (implementação concreta de `PersistenciaDocumentoBase` para o documento — achado E4-A05); `OP-E4-08`; RN-05-001, RN-05-007, RN-05-020. **Branch:** `feat/mod-05-e4-servico-portas` · **Commit:** `feat(mod-05): portas e validações cross-módulo do documento (E4-T05b)` · **Depende de:** E4-T05a
- **Decisões da implementação (2026-12-23):** (1) `DocumentoPersistencia` implementa as validações; aplicar operação/condição, valor convertido, gravar e excluir (OP-E1-01/02/07..09) recusam com mensagem explícita até a E4-T07 (OP-E4-01/06; a T05c cobre só VAL-E1-12..26); (2) operação inexistente é recusada como inválida (o legado engole a falha do `Operacao.Retornar` e devolve inválida); tipo de documento e condição de pagamento inexistentes passam, como no legado, e a FK do banco recusa; (3) `NumeroAutorizacao` só com espaços vira `""`, como o `Trim` do legado; (4) item financeiro padrão que não aceita a operação é descartado em silêncio (`CarregarItemFinanceiro:717-723`); (5) `RateioTributoPendente` recusa quando o parâmetro `UsaClasse` está ligado e o documento tem tributos; `ComissaoDocumentoPendente` recusa a alteração de percentual de comissionado de documento já gravado.

### E4-T05c · `GeracaoParcelasService` da parcela do documento + VAL-E1 · tipo: service
- **Objetivo:** implementação concreta de `GeracaoParcelasService` (E1-T03) para `DocumentoParcela` — validações de vencimento, número e valor da parcela conforme a condição de pagamento (porta da condição da E4-T05b). Criada pelo achado E4-A05 (decisão do usuário, 2026-12-23); 1 `[Fact]` por `VAL-xx`.
- **Cobre:** `VAL-E1-12..26` (`VAL-E1-12` = faixa do valor/dias do item financeiro do documento); RN-05-001, RN-05-020. **Branch:** `feat/mod-05-e4-geracao-parcelas` · **Commit:** `feat(mod-05): geração e validação de parcelas do documento (E4-T05c)` · **Depende de:** E4-T05b

### E4-T06 · Cálculo de itens financeiros (paridade) · tipo: parity
- **Objetivo:** `CalculadoraItemFinanceiro` (juros a.m., multa %, desconto, conversão por índice) transcrita **sem refatorar** (Regra 5); golden tests com igualdade exata de `decimal`.
- **Cria:** `Application/Bases/CalculadoraItemFinanceiro.cs`, `tests/.../E4/Parity/*ParityTests.cs`, `golden/CALC-E4-*.csv`.
- **Cobre:** todas as `CALC-xx#E4` — documento `CALC-E4-01..11` (`CALC-E4-12` é de contratos, fora do MOD-05) e parcela/movimento `CALC-E4-13..25` (`CALC-E4-20` depende da condição do MOD-02); RN-05-001, RN-05-007, RN-05-008, RN-05-020.
- **Constituição:** Artigo IX.3.
- **Branch:** `feat/mod-05-e4-paridade-calculo` · **Commit:** `test(mod-05): paridade de cálculo de itens financeiros (E4-T06)` · **Depende de:** E4-T05c
- **Feito (2026-12-23):** golden gerados executando o legado em .NET Framework 4 (`golden/legado/GeradorGoldenE4.cs` → `tests/.../E4/golden/CALC-E4-*.csv`, 21 arquivos, 133 casos, `origem=legado`). Fórmulas em **dois** arquivos: `Application/Bases/CalculadoraItemFinanceiro.cs` (CALC-E4-10, 11, 22) e `Application/Bases/CalculoDocumentoFinanceiro.cs` (documento, parcela e movimento: CALC-E4-01..09, 13..19, 21, 23..25) — o segundo arquivo não estava em **Cria**, porque a maioria das fórmulas do E4 não é de item financeiro. **Decisão do usuário:** as fórmulas do E4 calculam em `double`, como o legado (exceção à regra do E3 de só arredondar em `double`; nova sobrecarga `ArredondamentoFinanceiro.Arredondar(double, int)`): em `decimal`, 3 dos 133 casos divergiam (100 − 99,995 → 0,01 em vez de 0,00; percentual de rateio e contra-partida com 28 dígitos em vez de 15). Fora: `CALC-E4-12` (contratos) e `CALC-E4-20` (vencimento padrão — fórmula da `CondicaoPagamento` do MOD-02, ainda não migrada; fica pendente para quando o MOD-02 migrar a condição). A transição da situação no cancelamento recebe o pendente por parâmetro (DÚVIDA-E4-11, a decidir na E4-T07).

### E4-T07 · Handlers de documento (ROT) — dividida em T07a0, T07a1, T07a2, T07b, T07c (decisões de 2026-12-24)
- **Escopo original:** `IncluirDocumentoHandler` (gera parcelas pela condição de pagamento + itens + rateio), `AlterarDocumentoHandler`, `ExcluirDocumentoHandler` (OP-E4-02), `CancelarDocumentoHandler`, `ManutencaoDocumentoHandler` (OP-E4-12), `ManutencaoParcelaHandler` (OP-E4-22), com a geração/recálculo de parcelas (OP-E4-18..21) e a gravação das parcelas com a trigger (OP-E4-17, 28). **Aprovação da parcela a pagar** é do E14 (`AprovacaoDoctoPagarView`); movimento da parcela (`OP-E4-23..25`) é do E6/E7. 1 transação cada; testes integração + rollback por `OP-xx#E4`.
- **Cobre (somando as quatro):** `OP-E4-01..07, 09, 10, 12..15, 17..22, 28` (os demais: `OP-E4-27` → E4-T05a, `OP-E4-08` → E4-T05b; `11, 23..25` → E6/E7; `16` → E7/E8 e módulos donos; `26` → E14); `VAL-E4-10..12, 25, 26`; `CALC-E4-20, 26`; RN-05-001, RN-05-007, RN-05-015.
- **Decisões do usuário (2026-12-24), antes da implementação:**
  1. dividir em quatro tarefas, cada uma com sua branch e PR;
  2. **DÚVIDA-E4-6:** a trigger da parcela é atendida com **um `SaveChanges` por parcela** dentro da transação do handler (o resto do módulo continua com lote);
  3. **DÚVIDA-E4-11:** no cancelamento, a transição do documento usa o **pendente depois do cancelamento** (divergência possível do legado, a confirmar com o legado em execução);
  4. **DÚVIDA-E4-5:** gravar com condição de pagamento 0 **recusa com mensagem** (`Result`) antes de chegar à FK;
  5. **`CondicaoPagamento.GerarParcela` (MOD-02)** é migrada numa tarefa própria (E4-T07a0), no GestaoFinanceira, lendo a condição pelo adapter só-leitura, sem alterar o AcessoGlobal;
  6. **sequencial do tipo de documento** (`TipoDocumento.GerarProximoSequencial`) e **histórico padrão** (`HistoricoPadrao.GerarHistorico`) são migrados na E4-T07a, atrás de porta;
  7. **E4-T07a dividida em T07a1 (gravação) e T07a2 (valores padrão da edição)**, cada uma com sua branch e PR; T07b e T07c dependem da T07a1;
  8. **Comissão (`CalculoComissao.SetComissao`, MOD-02, não migrada):** porta pendente `IComissaoGravacaoPorta` → `ComissaoGravacaoPendente` — recusa só quando a regra se aplica (documento Aberto + a receber + origem Documento) **e** há comissionado; sem comissionado grava normalmente;
  9. **Rateio do documento (CLR-01, MOD-02, não migrado):** porta pendente `IRateioDocumentoPorta` → `RateioDocumentoPendente` — recusa só quando a operação tem regra de rateio na filial (`GLOOPERACAOFILIAL.IDGLOREGRARATEIO`; 7 de 58 operações no banco de dev) ou o documento já tem rateio gravado (`FINMOVIMENTORATEIO`, processo 133); fora disso grava sem rateio.
- **DÚVIDA-E4-3 resolvida (2026-12-24)** lendo o framework: `ObjectGenerator.IdOrigem/IdProcessoOrigem` (ObjetoNegocio.cs:2483-2508) devolvem a origem do próprio gerador quando não há `DadosOrigemGerador` (`OrigemPropria`) — no cancelamento pela tela, `IDORIGEM = IdDoctoCancelado` e `IDPROCESSOORIGEM = CancelamentoDocumentoFinanceiro` (644).

### E4-T07a0 · Geração das parcelas pela condição de pagamento (paridade) · tipo: parity
- **Objetivo:** transcrever `CondicaoPagamento.GerarParcela` e o vencimento padrão da parcela (`ParcelaBaseLista.RetornarDataVecto` → `RetornarNovoVencimentoParcela`) sem refatorar, com golden gerados executando o legado; porta da condição completa para a geração.
- **Cria:** `Application/Bases/CondicaoPagamentoCalculo.cs`, `golden/legado/GeradorGoldenE4Condicao.cs`, `tests/.../E4/golden/CALC-E4-20-*.csv` e `CALC-E4-26-*.csv`, `tests/.../E4/Parity/CondicaoPagamentoParityTests.cs`. **Altera:** `ICadastroDocumentoConsulta` + adapter (`ObterCondicaoGeracaoAsync`), `CalculoDocumentoFinanceiro` (helper do valor por parcela passa a `internal`), `GoldenE4` (helper de feriado), cadastro falso dos testes.
- **Cobre:** `CALC-E4-20`, `CALC-E4-26`; RN-05-001, RN-05-020.
- **Branch:** `feat/mod-05-e4-gerar-parcela` · **Commit:** `test(mod-05): geração de parcelas pela condição de pagamento (E4-T07a0)` · **Depende de:** E4-T06
- **Feito (2026-12-24):** 41 casos golden gerados executando o legado em .NET Framework 4 (31 de `CALC-E4-26`, 10 de `CALC-E4-20`), igualdade exata; conta em double como o resto do E4. Comportamentos do legado mantidos: dia fixo maior que o mês → erro; divisão por quantidade 0 → erro; tipo de vencimento nulo age como "antecipa"; sem regras parceladas → nenhuma parcela; valores não arredondados (o arredondamento é o `CALC-E4-17`). Nova **DÚVIDA-E4-12** (condição semanal sem dia da semana: o laço do legado nunca termina — aqui lança).

### E4-T07a1 · Incluir e alterar documento (gravação) · tipo: operation
- **Objetivo:** `IncluirDocumentoHandler` e `AlterarDocumentoHandler` (1 transação cada) — persistência do documento (OP-E4-01: validação, valor convertido OP-E1-09, condição 0 recusada, situação CALC-E4-03, portas pendentes de comissão/rateio, usuário de inclusão e liberação automática, sequenciais, número pelo tipo sequencial, histórico padrão, auditoria), aplicar a condição de pagamento (OP-E1-08 / OP-E4-06: `DefinirCondicaoPagamentoAsync`, `PermiteAplicarCondicaoPagto`), geração/inclusão/recálculo/propagação das parcelas (OP-E4-18..21), preparação das parcelas (OP-E4-17) e gravação com a trigger (OP-E4-28 — um `SaveChanges` por parcela). Na alteração, o que a tela não edita (valores liquidados/cancelados/revertidos, auditoria de inclusão, liberação, origem; na parcela, aprovação e boleto [E14]) vem do documento gravado.
- **Cobre:** `OP-E4-01, 06, 17..21, 28`; `OP-E1-01, 08, 09`; DÚVIDA-E4-5, DÚVIDA-E4-6; RN-05-001, RN-05-007, RN-05-015, RN-05-020.
- **Branch:** `feat/mod-05-e4-handlers-inclusao` · **Commit:** `feat(mod-05): incluir e alterar documento (E4-T07a1)` · **Depende de:** E4-T07a0

### E4-T07a2 · Valores padrão da edição do documento · tipo: operation
- **Objetivo:** serviço que a tela chama ao trocar operação, entidade ou valor: aplicar a operação (OP-E1-07 / OP-E4-03..05: tipo de documento, histórico e tributos da operação), itens e comissionado padrão da entidade (OP-E4-07, 09), ação padrão e recálculo dos tributos ao mudar o valor (OP-E4-14, 15). Lê cadastros do MOD-02 por adapter só-leitura (configuração e tributos da operação, comissionado do cliente). Até lá `AplicarOperacaoAsync` recusa com `MsgPendenteOperacao` (removida nesta tarefa).
- **Cobre:** `OP-E4-03..05, 07, 09, 14, 15`; `OP-E1-07`.
- **Implementado (2026-12-24):** os setters do legado viram métodos do `DocumentoPersistencia` que a tela chama: `AplicarAcaoPadraoAsync`, `DefinirPagarReceberAsync`, `DefinirEntidadeAsync`, `DefinirOperacaoAsync` (+ `AplicarOperacaoAsync`), `AdicionarTributoAsync` / `RemoverTributoAsync` / `DefinirPercentualTributoAsync` / `DefinirValorTributoAsync`, `DefinirValorAsync`, `SincronizarTaxaCartaoAsync` e `PortadorPadraoAsync`; 5 leituras novas na porta de cadastro (operação padrão, tributos da operação, tributo com classe e alíquota vigente, comissionado padrão, condição padrão da entidade).
- **Decisões (2026-12-24):** (1) **fonte do legado:** `Documento.cs` e `DocumentoFinanceiroBase.cs` do repositório foram alterados pelo commit `93fae25` (strangler); a referência passa a ser o **original do `projeto_tag_1906.rar`** (decisão do usuário). Consequências: o portador padrão a receber é o do ClienteFilial, com o parâmetro como reserva (`GetPortadorDefault` — **corrige a E4-T07a1**, nesta mesma branch); a condição padrão do cliente vem de `GLOCLIENTEEMPRESA.IDGLOCONDICAOPAGAMENTO`; a mensagem do VAL-E1-05 volta ao texto original, com o erro de digitação (`'Instiuição financeira'`); (2) o parâmetro `AcaoPadraoDoctoFinanceiro` é lido como o legado (`ParametroValor.GetEnumerator`: casa pelo nome do membro, sem diferenciar maiúsculas; senão 0 → Receber) — o banco de dev guarda o rótulo "A Receber", que não casa; (3) operação sem o registro do tipo (`GLOOPERACAOPAGAR/RECEBER/MOVIMENTOCARTAO`) recusa com mensagem da API (no legado, `OperacaoPadrao` nulo dá erro genérico); em qualquer erro do OP-E1-07, operação, histórico e tipo de documento ficam zerados, como o `catch` do legado; (4) regra de rateio da operação, rateio por classe (VAL-E4-13/16) e comissão seguem nas portas pendentes (decisões 8 e 9 da T07); (5) os "erros engolidos" do legado (cliente, ClienteFilial, comissionado ou ClienteEmpresa inexistentes) viram "não encontrado" na porta; falha de infraestrutura não é engolida; (6) os tributos da operação são recalculados uma vez ao fim (o legado recalcula a cada tributo — o resultado final é o mesmo).
- **Branch:** `feat/mod-05-e4-valores-padrao` · **Commit:** `feat(mod-05): valores padrão da edição do documento (E4-T07a2)` · **Depende de:** E4-T07a1

### E4-T07b · Excluir e cancelar documento · tipo: operation
- **Objetivo:** `ExcluirDocumentoHandler` (OP-E4-02, com a exclusão dos comissionados — OP-E4-13) e `CancelarDocumentoHandler` (OP-E4-10, com as decisões das DÚVIDA-E4-3 e 11); validações de exclusão e de remoção.
- **Cobre:** `OP-E4-02, 10, 13`; `VAL-E4-10..12, 25, 26`; RN-05-001, RN-05-007.
- **Implementado (2026-12-24):** `DocumentoPersistencia.ExcluirAsync(idDocumento, validarProcessoOrigem)` (o override da base usa `true`, o padrão do legado) e `CancelarAsync(idDocumento, parcelas, motivo, dataMovimento)`; `ExcluirDocumentoHandler` e `CancelarDocumentoHandler` (1 handler = 1 transação); `IDocumentoRepository.ExcluirAsync` / `GravarCancelamentoAsync` / `PossuiCancelamentoAsync`; `DocumentoValidador.MensagemRemocao` (VAL-E4-25/26); portas `IRateioDocumentoPorta` e `IComissaoGravacaoPorta` ganham `ValidarExclusaoAsync` / `ValidarCancelamentoAsync`. Testes: `E4/ExclusaoCancelamentoDocumentoTests.cs`. Legado conferido no original do `.rar` (os trechos de exclusão e cancelamento são iguais aos do repositório).
- **Decisões (2026-12-24):** (1) **comissão e rateio** (MOD-02, não migrados): mesma política da T07a (decisão do usuário) — exclusão recusa se o documento tem rateio gravado (`FINMOVIMENTORATEIO`, processo 133) ou se é a receber com comissionado (`SetComissao` Excluir, OP-E4-13); cancelamento recusa se tem rateio gravado (contrapartida invertida do `CancelarRateio`) ou se não é a pagar e tem comissionado (`AtualizarComissaoCancelada`). (2) **cancelamento gravado** impede a exclusão (`FK_FINDOCTOCANCELADO_FINDOCUMENTO`, que no legado vira erro de banco): recusa com *"Existem cancelamentos para este documento."* no mesmo texto acumulado do `ValidarExclusao` (decisão do usuário). (3) **VAL-E4-25/26:** só as mensagens, como função pura que devolve o texto (vazio = pode seguir) e recebe a sigla do tipo de documento; a remoção completa (OP-E4-11, VAL-E4-44) continua no E7 (decisão do usuário). (4) **DÚVIDA-E4-11:** a situação do documento usa o pendente depois do cancelamento; **DÚVIDA-E4-3:** origem = o próprio `IdDoctoCancelado`, processo `CancelamentoDocumentoFinanceiro` (644). (5) `DocumentoManutencao` / `DocumentoParcelaManutencao` gravam só `ValorCancelado` e `IdSituacao` (as outras colunas mapeadas voltam com o valor carregado; sem auditoria de alteração); uma parcela por comando também no UPDATE e no DELETE (a trigger é `FOR INSERT, UPDATE, DELETE`). (6) Sequenciais `DoctoCancelado` e `DoctoCanceladoParcela` (nome da classe, como no E2/E3). (7) **Verificações da API, texto meu:** cancelamento sem parcelas (*"Informe as parcelas a cancelar."*) e parcela de outro documento (*"A parcela {0} não pertence a este documento."*) — a tela do legado só deixava marcar parcelas do documento. (8) As FKs de outros módulos sobre o documento/parcela (CT-e, NFS, vendas, CNAB, imagem, programação de cobrança, comissão) continuam recusando pelo banco, como no legado — a validar no SQL real na E4-T08.
- **Branch:** `feat/mod-05-e4-handlers-cancelamento` · **Commit:** `feat(mod-05): excluir e cancelar documento (E4-T07b)` · **Depende de:** E4-T07a1

### E4-T07c · Manutenção do documento e da parcela · tipo: operation
- **Objetivo:** `ManutencaoDocumentoHandler` (OP-E4-12 — escrita parcial + regravação do rateio) e a escrita parcial da parcela (OP-E4-22 — UPDATE só das colunas, sem entidade própria).
- **Cobre:** `OP-E4-12, 22`; RN-05-001, RN-05-007.
- **Implementado (2026-12-25):** `DocumentoManutencaoService.ExecutarAsync(ManutencaoDocumento)` + `ManutencaoDocumentoHandler` (1 transação, como `FDocumentoManutencao.PersistirDocumento`); `IDocumentoRepository.AtualizarDocumentoManutencaoAsync` (só `NUMERODOCUMENTO`, `NUMEROCEDENTE`, `HISTORICO`), `AtualizarParcelaManutencaoAsync` (só as colunas do `DocumentoParcelaManutencao.Assimilar`, uma parcela por comando) e `GravarItensFinanceirosManutencaoAsync`; porta `IImagemBoletoParcelaPorta` (`ImagemBoletoParcelaSql`: `DELETE FROM FINDOCUMENTOPARCELAIMAGEM` no contexto de escrita); `IRateioDocumentoPorta.ValidarManutencaoAsync`. Testes: `E4/ManutencaoDocumentoTests.cs` (28). Legado lido: `FDocumentoManutencao.cs`, `DocumentoManutencao.cs`, `DocumentoParcelaManutencao.cs` (sem commits no repositório = snapshot original).
- **Decisões (2026-12-25):** (1) **escopo** (decisão do usuário): o handler reproduz a transação inteira da tela — documento, parcelas editadas, itens financeiros (inclui, altera, exclui) e a exclusão da imagem do boleto quando o boleto é desmarcado; a `matriz-rot.md` (OP-E4-12) foi completada com os itens financeiros e a imagem. (2) **rateio** (decisão do usuário): o comando tem `AlterarRateio`; ligado, a porta pendente recusa ("Regravar o rateio do documento na manutenção depende do rateio do MOD-02, ainda não migrado."). (3) **travas da tela → validação no servidor** (decisão do usuário): documento só Aberto ou Liquidado parcial; número só muda se o tipo de documento não é sequencial; parcela só Aberta ou Liquidada parcial; boleto desmarcado não volta (mensagem do legado, sem prefixo, como o `Mensagem.Informar`). As três primeiras usam textos meus — o legado só bloqueava os campos, e o texto da recusa do documento está no recurso de idioma (`LanguageManager` item 1), fora do snapshot. (4) **API sem estado:** o documento é regravado se número, cedente ou histórico mudaram (o `updateDocto`); cada parcela enviada é uma parcela editada; `ItensFinanceiros` null = aba não mexida, lista enviada = lista final. Item com id que não é do documento é recusado (mensagem minha, a tela não permitia o caso). (5) **itens:** as validações do `DoctoItemFinanceiro.Persist` aplicadas à lista — item repetido (VAL-E4-19) e item × operação (VAL-E4-14). (6) A manutenção não grava auditoria, nem a regravação dos valores/situação (o `DocumentoManutencao` regrava com o valor carregado). Não verificado: o `DELETE` da imagem, a trigger no UPDATE parcial e o rollback no SQL Server real — E4-T08.
- **Branch:** `feat/mod-05-e4-handlers-manutencao` · **Commit:** `feat(mod-05): manutenção do documento e da parcela (E4-T07c)` · **Depende de:** E4-T07a1

### E4-T08 · Controllers E4 · tipo: contract
- **Escopo original:** `contracts/documento.md` + controllers + validação no SQL Server real. **Dividida em T08a/T08b** (decisão do usuário 2026-12-25): contrato e controllers de um lado; testes BancoReal com rollback do outro.

### E4-T08a · Contrato e controllers do documento e da parcela · tipo: contract
- **Objetivo:** reescrever o `contracts/documento.md` pelo implementado e expor as consultas, as operações (incluir, alterar, excluir, cancelar, manutenção) e a edição (valores padrão, sem gravar).
- **Cobre:** `contracts/documento.md`. **Branch:** `feat/mod-05-e4-controllers` · **Commit:** `feat(mod-05): controllers E4 (E4-T08a)` · **Depende de:** E4-T07a1, E4-T07a2, E4-T07b, E4-T07c
- **Implementado (2026-12-25):** `DocumentoController` (consultas, operações e `edicao/*`) e `ParcelaController` (consultas); `Domain/DTOs/DocumentoEdicaoDtos.cs` (DTOs de entrada/edição + `DocumentoEdicaoMapper` DTO ↔ entidade). Testes: `E4/ControllersE4Tests.cs` (29). API em Development: consultas GET contra o banco de dev.
- **Decisões (2026-12-25):** (1) **contrato reescrito** pelo implementado (decisão do usuário): empresa e filial do usuário logado, como no E2 (o rascunho tinha `{idFilial}` na rota); a aprovação da parcela sai para o E14; a manutenção é do documento (`PUT /documento/{id}/manutencao`), como a `FDocumentoManutencao`. (2) **edição** (decisão do usuário): um `POST /documento/edicao/{ação}` por valor padrão, que devolve o documento editado sem gravar. (3) Documento inexistente nas operações → 404 (mensagem `Documento não encontrado.`); o id do corpo do PUT tem de ser o da rota. (4) Texto nulo no DTO vira vazio na entidade (`NumeroDocumento`, `Historico`, `NumeroCedente` não são anuláveis no domínio). Mensagens novas da API: corpo × rota, tributo ausente, item ausente. (5) **ação padrão × nível Perfil** (achado ao subir a API; decisão do usuário): `AcaoPadraoDoctoFinanceiro` é parâmetro do nível Perfil (`IDTIPOPARAMETRO = 161`), que o `ParametroRepository` recusa (`NotSupportedException`, adiado em 2026-10-21) — os testes da T07a2 usavam o repositório simulado. Até o nível Perfil existir, `AplicarAcaoPadraoAsync` não lê o parâmetro e aplica Receber (o padrão do legado sem valor; no banco de dev o resultado é o mesmo, o rótulo "A Receber" não casa com o enum). É o único parâmetro de Perfil que o MOD-05 usa (conferido no banco de dev). Pendência: ler o parâmetro quando o MOD-02 suportar o nível Perfil.

### E4-T08b · Validação no SQL Server real (BancoReal, com rollback) · tipo: operation
- **Objetivo:** testes de integração marcados `BancoReal` (o CI pula) rodando os handlers contra o banco de dev dentro de uma transação sempre desfeita: trigger `TRGFINDOCUMENTOPARCELA` (estatística do cliente conta cada parcela — um comando por parcela), rollback em falha, `DELETE` da imagem do boleto, UPDATE parcial e FKs de outros módulos na exclusão.
- **Cobre:** pendências de SQL real das E4-T07a1..T07c. **Branch:** `feat/mod-05-e4-banco-real` · **Commit:** `test(mod-05): validação do documento no SQL Server real (E4-T08b)` · **Depende de:** E4-T08a
- **Implementado (2026-12-25):** `E4/BancoReal/DocumentoBancoRealTests.cs` (7 testes `Categoria=BancoReal`, lidos de `VERSATUS_SQL_CONNECTION`): uma `SqlConnection` para os contextos de escrita e leitura, transação externa sempre desfeita no `DisposeAsync`; a transação de cada handler vira um savepoint dela (`RepositorioComSavepoint`, `DispatchProxy` sobre o `DocumentoRepository` real), então o rollback do handler também roda de verdade. Adaptadores reais (`CadastroDocumentoConsulta`, `CalendarioConsulta`, `DataBloqueioConsulta`, `ImagemBoletoParcelaSql`, portas pendentes); parâmetros e sequencial simulados (IDs a partir de 900000). Cadastros do banco de dev: filial 1, operação 9, cliente 2, tipo de documento 3, condição 2 ("Livre"), índice 1, portador 1, forma de cobrança 1. Conferido no fim: `FINDOCUMENTO`, `FINDOCUMENTOPARCELA`, `GLOESTATISTICACLIENTE`, `FINDOCUMENTOPARCELAIMAGEM` e `FINDOCTOCANCELADO` continuam vazias.
  - **Verificado no SQL Server:** inclusão com 2 parcelas → a trigger soma quantidade 2 e valor 400 na estatística 464 (um comando por parcela, DÚVIDA-E4-6); FK da parcela recusa → nada do documento fica gravado; alteração das parcelas mantém a estatística coerente (UPDATE tira o antigo e põe o novo); manutenção grava só as colunas da tela e apaga a imagem do boleto; cancelamento de todas as parcelas deixa o documento Cancelado e a trigger tira as 2 parcelas pendentes; exclusão apaga tudo e desfaz a estatística; imagem do boleto (FK sem cascata) barra a exclusão e nada é apagado.
  - **Corrigido (achado do banco real):** as parcelas e o documento novos eram gravados com `VALORLIQUIDADO`/`VALORREVERTIDO`/`VALORCANCELADO` (e, na parcela, `ITEMFINANCEIRO`/`ITEMFINANCEIROCONVERTIDO`; no documento, `VALORPARCELADO`/`VALORCONVERTIDO`) **NULL**; no legado essas propriedades são `double` no Gentle e vão como 0. Com NULL a trigger gravava a estatística do cliente com valor NULL. `DocumentoPersistencia.ZerarValoresNaoInformados` grava 0 quando o valor não foi informado (ou foi lido NULL, como o legado ao regravar); teste InMemory `Gravacao_ValoresNaoInformados_SaoGravadosComoZero`.
  - **Não coberto:** FKs de CT-e, NFS, vendas e CNAB na exclusão — exigiriam semear tabelas de outros módulos; o comportamento (o banco recusa, a transação desfaz) é o mesmo verificado com a imagem do boleto.

### E4-T09 · Frontend Documento/Parcela — dividida em T09a0 / T09a / T09b (decisão do usuário, 2026-12-25)
- **Reclassificação (decisão do usuário):** a `FDocumento` herda `FBaseCadastro` no legado (Novo, Excluir, lista, formulário em abas) → **Padrão A**, com Cancelar e Manutenção como **ações de operação** sobre o documento aberto, em diálogos próprios (no legado são telas separadas: cancelamento e `FDocumentoManutencao`). O "Padrão C" anterior estava errado.
- **Série:** a `FDocumento.lookupSerie` liga `IdSerieDocumento`, propriedade que não existe no `Documento` do legado (nem no original do `.rar`) — campo morto, fica fora da tela (pendência na spec).

### E4-T09a0 · Listas da tela do documento (lookups) · tipo: contract
- **Objetivo:** endpoints só leitura em `/api/financeiro/lookups` para os combos da `FDocumento` que a API não tinha: operações (pelo tipo da ação), tipos de documento (pela disponibilidade), portadores, índices econômicos, itens financeiros, tributos, comissionados e bandeiras de cartão. Entidade, condição de pagamento e forma de cobrança já existiam.
- **Branch:** `feat/mod-05-e4-lookups` · **Commit:** `feat(mod-05): listas da tela do documento (E4-T09a0)` · **Depende de:** E4-T08a
- **Implementado (2026-12-25):** `ILookupFinanceiroConsulta` / `LookupFinanceiroConsulta` (SQL na `ReadConnection`, `TOP 100`, filtro por texto ou id) + `ILookupFinanceiroService` / `LookupFinanceiroService` + 8 rotas no `LookupFinanceiroController`. Filtros do legado: operação pelo `IdTipoOperacao` da ação (`lookupOperacao_GetExtraFilter`: Pagar → Pagar, Movimento cartão → Movimento cartão, senão Receber); tipo de documento `IdDisponibilidade IN (Ambos, Pagar ou Receber)` (`GetFiltroTipoDocumento` — o movimento cartão usa a de Receber); portador e comissionado da filial do ambiente. Testes: `E4/LookupDocumentoTests.cs` (filtros, filial, controller) e `E4/BancoReal/LookupDocumentoBancoRealTests.cs` (o SQL no banco de dev). API em Development: as 8 rotas respondem 200 no banco de dev.
- **Decisões:** sem filtro de `ATIVO`, como as listas do E3 (o `LookupHelper` do legado não aplica filtro geral de ativo); descrição = `DESCRICAO` (`NOME` no portador, `NOMECOMERCIAL` no comissionado). Classe do tributo (`FINCLASSE`) fica fora: só aparece com `UsaClasse`, e com ele ligado o documento com tributo é recusado até o rateio do MOD-02 (porta pendente).

### E4-T09a · Tela do documento (Padrão A + ações) — dividida em T09a1 / T09a2 (decisão do usuário, 2026-12-25)
- Spec `docs/spec_fdocumento.md` v1.0 **aprovada** em 2026-12-25, com as propostas das DÚVIDA-FD1 (nome da entidade e descrição da operação na grade) e DÚVIDA-FD2 (só a rotina 44 abre a tela; 325/326 sem tela própria).

### E4-T09a1 · Tela do documento — consulta · tipo: frontend
- **Objetivo:** `src/pages/Financeiro/FDocumento/`: lista paginada com os filtros do `GET /documento/paginado` e o documento aberto **somente leitura** com todas as abas (Principal, Parcela com Movimento da parcela, Tributo, Item financeiro, Comissionado, Movimento cartão; Rateio oculto — UI-D11). Rota `/financeiro/documento` (rotina 44). Backend: `DocumentoListaDto` ganha `NomeEntidade` e `DescricaoOperacao` (DÚVIDA-FD1).
- **Cobre:** spec §7 C1, C2; UI-D05, UI-D09, UI-D10, UI-D11. **Pronto quando:** `dotnet test` + `npm run build` + `npm test` verdes.
- **Decisões (2026-12-25):** os componentes de cadastro compartilhados ganham o modo só leitura (`BaseCadastroConfig.somenteLeitura()`, sem Novo/Excluir/Salvar) e a rota de detalhe própria (`getDetalheUrl`), ambos com padrão que mantém as telas existentes; as descrições dos códigos no formulário vêm das listas já existentes (`lookups/*?texto={id}`, `GET /api/Entidade/{id}`, `GET /api/CondicaoPagamento/{id}`, `formas-cobranca`); os filtros de entidade e operação aceitam só o código. O schema das regras da §6 entra na T09a2, com a edição.
- **Branch:** `feat/mod-05-e4-frontend-documento` · **Commit:** `feat(mod-05): tela do documento financeiro — consulta (E4-T09a1)` · **Depende de:** E4-T09a0

### E4-T09a2 · Tela do documento — edição · tipo: frontend
- **Objetivo:** Novo / Alterar / Excluir e os valores padrão ao trocar ação, operação, entidade, tipo, emissão, condição, valor, tributos, itens financeiros e taxa (`POST /documento/edicao/*`). `schema.test.ts` 1 teste por linha da spec §6; `required` nos obrigatórios.
- **Cobre:** `VAL-xx#E4` visuais (spec §6: VAL-E4-02, 03, 05..07, 17..20, 22, 23, 27, 30, 31), C3–C6, C8, UI-D01..D10. **Pronto quando:** `npm run build` + `npm test` verdes.
- **Branch:** `feat/mod-05-e4-frontend-documento-edicao` · **Commit:** `feat(mod-05): tela do documento financeiro — edição (E4-T09a2)` · **Depende de:** E4-T09a1
- **Divisão (decisão do usuário, 2026-12-25):** a T09a2 ficou só com a edição; os diálogos Cancelar e Manutenção foram para a nova **E4-T09a3**.
- **Decisões (2026-12-25):**
  - **Incluir item financeiro (decisão do usuário):** novas rotas `POST edicao/item-financeiro/adicionar` e `/remover`. A inclusão copia cálculo, onde aplicar, dias e valor do cadastro do item (`CarregarItemFinanceiro`); item repetido ou que não aceita a operação → 400 com a mensagem do legado (VAL-E4-19 / `ItemFinanceiroOperacaoException`), em vez de descartar sem aviso. Item inexistente → *"O item financeiro {0} não existe."* (texto meu; a grade do legado só oferecia itens existentes).
  - **Tipo sequencial (UI-D04 / VAL-E4-02):** nova rota `GET /documento/tipo-documento/{id}/sequencial`; a tela trava o número e não o exige.
  - **Validação na tela:** as regras de §6 dependem do tipo sequencial, então o formulário valida com `documentoSchema(sequencial)` antes de gravar; o `getValidationSchema` do config continua `z.any()`.
  - **Documento bloqueado (UI-D06):** abre na consulta (somente leitura) com o motivo; o Salvar não faz nada. Textos do motivo são meus (no legado os campos só ficavam desabilitados).
  - **Gravação:** `POST`/`PUT` com `GravarDocumentoDto { documento, parcelas: Nenhum }` — as parcelas já vêm prontas da tela (geradas por `edicao/condicao-pagamento`).
  - **Emissão:** trocar a emissão com condição informada refaz as parcelas por `edicao/condicao-pagamento` (os vencimentos partem da emissão).
  - **Consulta em arquivo próprio:** `DocumentoConsulta` saiu do `index.tsx` para `DocumentoConsulta.tsx`, para não haver import circular com o formulário.
  - **`LookupField` (compartilhado com Caixa/Banco):** ganhou a prop opcional `buscar` (entidade e condição usam rotas paginadas do MOD-02, fora de `/lookups`); sem ela, o comportamento é o de antes.
  - **DÚVIDA-FD3 (boleto):** depois da confirmação de UI-D08 o legado chama `Parcelas.LimparDadosBoleto()`; a alteração nova preserva os dados de boleto do documento gravado (E4-T07a1), então o boleto **não** é limpo. Registrado na spec §8 — a decidir.

### E4-T09a3 · Tela do documento — Cancelar e Manutenção · tipo: frontend
- **Objetivo:** ações no documento aberto: diálogo **Cancelar parcelas** (`POST /documento/{id}/cancelar`, motivo e data) e diálogo **Manutenção** (`PUT /documento/{id}/manutencao`: número, cedente, histórico, cobrança das parcelas, itens financeiros), com o schema do cancelamento e 1 teste por regra.
- **Cobre:** spec §5.5 (Cancelar, Manutenção), §6 (regras do cancelamento), C7. **Pronto quando:** `npm run build` + `npm test` verdes.
- **Branch:** `feat/mod-05-e4-frontend-documento-acoes` · **Commit:** `feat(mod-05): tela do documento financeiro — cancelamento e manutenção (E4-T09a3)` · **Depende de:** E4-T09a2
- **Decisões (2026-12-25):**
  - **Onde ficam:** botões *Manutenção* e *Cancelar parcelas* no documento aberto (também no documento bloqueado para edição, pois os dois aceitam Liquidado parcial). Desabilitados enquanto houver alteração não gravada no formulário. Ao abrir, a validação de abertura do legado (`ValidarDocumento`) roda antes do diálogo; depois de gravar, a tela recarrega o documento (`GET /{id}/completo`) sem fechar a aba. A grade da lista só se atualiza na próxima busca.
  - **Cancelar:** textos do legado (itens 1–4 e 6 do `FCancelaDocumentoFinanceiro` e a linha 148); o legado para na primeira falha (data → motivo → parcelas), e a tela também. Aviso de boleto/remessa (`GetInfoBoletoRemessa`) com o texto do legado, inclusive o "Remesssa"; o nosso número sai do `NossoNumeroFormatado` da API. Aviso de data futura (`EmitirMensagemValidacaoData`) sob o campo, sem bloquear. Mensagens de sucesso ("Cancelamento gravado.", "Manutenção gravada.") são minhas.
  - **Manutenção:** número (só leitura se o tipo é sequencial), cedente (só a pagar, como UI-D05), histórico; parcela selecionada na grade com boleto, remessa, à vista, portador, forma de cobrança, banco/agência/conta, tipo de conta, favorecido, CPF/CNPJ e complemento; parcela fora de Aberta/Liquidada parcial fica só leitura. Marcar boleto numa parcela sem boleto é recusado com o texto do legado. Desmarcar o boleto desmarca a remessa (o servidor limpa os dois). Itens financeiros: editar dias/valor, remover e incluir (inclusão por `edicao/item-financeiro/adicionar`). O corpo leva só as parcelas alteradas e os itens só se a lista mudou; `alterarRateio` sempre falso (rateio do MOD-02).
  - **Fora (registrado na spec §8):** `ShowMensagemDataDocumentoOld` (aviso de documento antigo, depende de `DiasBloqueioDocumentos`) e `ShowMensagemClienteNegativado` depois do cancelamento.

### E4-T09b · Consulta de parcelas · tipo: frontend
- **Objetivo:** `docs/spec_fconsultaparcelafinanceiro.md` (aprovação antes do código) e `src/pages/Financeiro/FConsultaParcelaFinanceiro/`: filtros do legado (ação, situação, seleção por data de emissão) e as colunas que a API já devolve (filial, id/parcela, tipo, situação, vencimento, valor, pendente, entidade, complemento) + Detalhar (abre o documento). **Pendência E11 (decisão do usuário):** *Atr.*, *Item fin.* e *Total* vêm do `SelecaoDocumento` (E11) — não são calculados no frontend.
- **Decisões da execução (2026-12-25, spec v1.0 aprovada):**
  - **Backend (DÚVIDA-FC1):** o texto da tarefa dizia que a API já devolvia tipo, entidade e complemento — não devolvia. `FiltroParcelaDto` ganhou `pagarReceber`, `emissaoDe/Ate` (dia inteiro) e `numeroDocumento` (contém); `DocumentoParcelaListaDto` ganhou `complemento`, `valorPendente` (CALC-E4-13 no servidor), `siglaTipoDocumento` e `nomeEntidade`, lidos só para os ids da página (nova `ObterSiglasTiposDocumentoAsync`). Página vazia não consulta nomes. 3 testes de serviço + 1 BancoReal.
  - **Busca rápida e conversão (FC2/FC3):** só o número do documento; Id/nosso número/código de barras/autorização, forma de cobrança e a conversão pelo índice ficam para o E11, com *Atr.*, *Item fin.* e *Total*.
  - **Detalhar (FC4):** diálogo só leitura com a `DocumentoConsulta` (E4-T09a1), por botão ou duplo clique.
  - **Rota:** rotina 413 (`RotaWeb` NULL) → `/financeiro/consultaparcelafinanceiro` pelo `MenuService.FormatRota`; registrada no `AppShell`.
  - **Refator mínimo:** `porId`/`buscarEntidades` saíram do `DocumentoEdicaoForm.tsx` para `FDocumento/buscas.ts`, para a pesquisa reusar a busca de entidade por ação.
- **Pronto quando:** `npm run build` + `npm test` verdes.
- **Branch:** `feat/mod-05-e4-frontend-consulta` · **Commit:** `feat(mod-05): consulta de parcelas React (E4-T09b)` · **Depende de:** E4-T09a

### E4-T10 · Migration E4 · tipo: migration
- **Atenção (E4-T03):** a `BaselineE4` vazia já foi feita na E4-T03. Esta tarefa só gera migration se as T04..T09 mudarem o modelo; se não mudarem, basta confirmar que `HasPendingModelChanges` continua falso e registrar a tarefa como concluída sem commit de código.
- **Concluída (2026-12-25) sem migration nova:** depois da `BaselineE4` (`d76d863`, E4-T03) só a E4-T04 (`ad60391`) mexeu em mapeamento ou DbContext, e as T05..T09 não alteraram o modelo. Os 14 testes `MigrationBaseline*` passam, inclusive o guarda `HasPendingModelChanges` = falso. A ferramenta `dotnet ef migrations has-pending-model-changes` não roda porque a WebAPI não referencia `Microsoft.EntityFrameworkCore.Design` (pacote não adicionado: fora do escopo). Só este registro foi commitado.
- **Branch:** `feat/mod-05-e4-migration` · **Commit:** `setup(mod-05): migration E4 (E4-T10)` · **Depende de:** E4-T04

> **Itens do E4 fora do MOD-05** (registrados nas matrizes para não ficarem órfãos, sem tarefa aqui): `VAL-E4-43` (validação de parcelas de CT-e/NFS-e/MDF-e), `CALC-E4-12` (rateio por contrato), as montagens de `OP-E4-16` por frota, distribuição, CT-e, NFS-e e contrato, e `AssimilarDevolucao` de `OP-E4-24` (devolução de venda). Cada módulo dono migra com o `GeracaoParcelasService`/serviço do documento.

---

## Épico E5 — Movimento e Formas de Pagamento

> **Rateio do MOD-02 (CLR-01) — decisão 2026-12-25:** o MOD-02 ainda não migrou `RateioMovto`,
> `RateioMovtoItem` e `ManutencaoRateio`. As regras de rateio do E5 são analisadas normalmente e, na
> implementação, seguem a política do E4: **porta pendente** que só recusa quando a regra se aplica (operação
> com regra de rateio ou rateio informado), até o MOD-02 migrar. Deixa de ser pré-requisito bloqueante.
>
> **Divisão da análise (decisão 2026-12-25):** a E5-T01 virou T01a/T01b/T01c, como no E4. O gate
> `/analyze MOD-05 --epico E5` roda só ao fim da **E5-T01c**. O saldo do caixa/banco (`SaldoCaixaHelper`, na pasta
> `acesso.global` do legado, mas só com tabelas do financeiro) fica no MOD-05, dentro do E5. As regras que as telas
> impõem a uma operação (transferência, conciliação em lote, lançamento manual, recálculo) viram regras do
> servidor; o que é só de tela vai para a E5-T09.

### E5-T01a · Análise do movimento, das formas e do saldo · tipo: analysis
- **Objetivo:** `legacy-*-audit` + `legacy-calc-parity` de `MovimentoFinanceiro` (2136), `MovimentoFinanceiroUpdate`, `MovtoFinanceiroChequeEmitido`, `formapagamentomov` (+`lista`), as 11 `FormaMovInfo*` + base, `TrocoDinheiro` e o motor de saldo (`Saldo/SaldoManager`, `SaldoTransacao`, `SaldoItem`, `SaldoHelperBase`, `Helpers/SaldoCaixaHelper`).
- **Cria:** `analysis/E5-movimento.md`, `matriz-rtv.md#E5-movimento`, `matriz-rot.md#E5-movimento`, `golden/CALC-E5-mov.md`.
- **Cobre:** RN-05-002, RN-05-003, RN-05-004, RN-05-005; `VAL-E4-42` (vira `VAL-E5-50`).
- **Branch:** `feat/mod-05-e5-analise-movimento` · **Commit:** `docs(mod-05): análise de MovimentoFinanceiro e formas (E5-T01a)` · **Depende de:** E4-T10
- **Concluída (2026-12-25):** `VAL-E5-01..50`, `OP-E5-01..24`, `CALC-E5-01..11`; decisões D1–D4, Q1–Q9 e DÚVIDA-E5-1..5 em `analysis/E5-movimento.md`. Sem veredito (gate ao fim da T01c).

### E5-T01b · Análise do item financeiro, da aplicação e do rateio · tipo: analysis
- **Objetivo:** `legacy-*-audit` + `legacy-calc-parity` de `ItemFinanceiro` (+`Base`), `ItemFinanceiroOperacao` (+`Lista`), `aplicacaoitemfin` (+`Geral`, `Lista`, `GeralLista`), `AplicacaoItemFinReversao`, `ContraPartidaRateioDoctoFinanceiro`, `ManutencaoRateioFinanceiro`, `MovtoFinanceiroRateio` e `Saldo/Helpers/SaldoRateioHelper`; fecha a `VAL-E1-11` e a `OP-E1-05` atribuídas ao E5.
- **Cria:** `analysis/E5-item-rateio.md`, `matriz-rtv.md#E5-item-rateio`, `matriz-rot.md#E5-item-rateio`, `golden/CALC-E5-rateio.md`.
- **Cobre:** RN-05-004, RN-05-005, RN-05-020.
- **Branch:** `feat/mod-05-e5-analise-item-rateio` · **Commit:** `docs(mod-05): análise de item financeiro e rateio (E5-T01b)` · **Depende de:** E5-T01a
- **Concluída (2026-12-25):** `VAL-E5-51..62`, `OP-E5-25..38`, `CALC-E5-12..23`; Q10–Q16 e DÚVIDA-E5-6..9 em `analysis/E5-item-rateio.md`. `VAL-E1-11` ganha o `[Fact]` na E5-T04; a aplicação do item (OP-E5-28..31, CALC-E5-12..18) é consumida pelo E6; rateio (OP-E5-32..35, 38) = porta pendente (D2); motor do saldo do rateio a decidir no gate (DÚVIDA-E5-8). Sem veredito (gate ao fim da T01c).

### E5-T01c · Análise das operações das telas do caixa/banco · tipo: analysis
- **Objetivo:** `legacy-operation-audit` das telas `FTransferenciaContas` (8 ações, 2 movimentos numa transação), `FConciliacaoBancaria` (conciliação em lote + data de bloqueio `"conciliação"`), `FMovimentoCaixaBanco` (lançamento manual, confirmação de `ValidarValorMovto`) e `FRecalculoSaldoFinanceiro`. Separa as regras do servidor (`VAL`/`OP`) do que é só de tela (E5-T09). Ao final, `/analyze MOD-05 --epico E5`.
- **Cria:** `analysis/E5-telas.md`, `matriz-rtv.md#E5-telas`, `matriz-rot.md#E5-telas`; veredito do E5 no `analyze-report.md`.
- **Cobre:** RN-05-002, RN-05-003, RN-05-005.
- **Branch:** `feat/mod-05-e5-analise-telas` · **Commit:** `docs(mod-05): análise das telas do caixa/banco + gate E5 (E5-T01c)` · **Depende de:** E5-T01b
- **Concluída (2026-12-26):** `VAL-E5-63..100`, `OP-E5-39..45`, `CALC-E5-24`; Q17–Q21 e DÚVIDA-E5-10..12 em `analysis/E5-telas.md`. Gate `/analyze MOD-05 --epico E5` ✅ (`analyze-report.md`, rodada E5).

### E5-T02 · Entidades + mappings E5 · tipo: domain
- **Objetivo:** entidades com tabela: `MovimentoFinanceiro` (`FINMOVIMENTO`, + `MovtoFinanceiroCheque` especialização), `ItemFinanceiro` (`FINITEMFINANCEIRO`, global, sem filial) e `ItemFinanceiroOperacao` (`FINITEMFINANCEIROOPERACAO`); modelos transitórios (sem tabela): `formapagamentomov`, `FormaMovInfo*` (11 + `TrocoDinheiro`). `FINMOVIMENTORATEIO` e `GLOMANUTENCAORATEIO` ficam atrás da porta de rateio pendente (D2) e não são mapeadas aqui; `AplicacaoItemFin`(+Geral) e `ContraPartidaRateioDoctoFinanceiro` são modelos do **E6/E7** (gate E5, E5-A02).
- **Cobre:** E5-T01a..c; mapas de colunas de `analysis/E5-movimento.md §2` e `analysis/E5-item-rateio.md §2`; RN-05-003, RN-05-006.
- **Branch:** `feat/mod-05-e5-entidades` · **Commit:** `feat(mod-05): entidades e mappings E5 (E5-T02)` · **Depende de:** E5-T01c (gate E5 ✅); rateio do MOD-02 como porta pendente
- **Decisões do usuário (2026-12-26):** (1) os modelos transitórios das formas (`formapagamentomov`, `FormaMovInfo*`, `TrocoDinheiro`) **movidos para a E5-T04**, junto com o serviço que os preenche e valida; (2) `BaselineE5` **antecipada da E5-T08** (mesmo motivo da E4-T03: o guarda `HasPendingModelChanges`); (3) `FINITEMFINANCEIRO.VALOR` aceita NULL e a base `ItemFinanceiroBase.Valor` é `decimal`: NULL é lido como 0, sem mudar a base.
- **Concluída (2026-12-26):** `MovimentoFinanceiro` (31 colunas, trigger `TRGFINMOVIMENTOSALDOCAIXABANCO`, `IDX_FINMOVIMENTO01/02`), `ItemFinanceiro` (21) com o filho `ItemFinanceiroOperacao` (11, `IDX_FINITEMFINANCEIROOPERACAO1` único) e a `BaselineE5` vazia. `MovtoFinanceiroCheque` não vira entidade: é a mesma tabela, e a diferença é de comportamento (E5-T04/T06). VALOR do item: um conversor de valor (`convertsNulls`) passou no teste em memória, mas falhou no banco real ("Data is Null"); a coluna ficou mapeada numa propriedade privada `ItemFinanceiro.ValorColuna` (`decimal?`, NULL → 0; grava o `Valor`), e o modelo fica com a mesma nulidade do banco. Testes: `E5/MigrationBaselineE5Tests` (10) e `E5/BancoReal/ItemFinanceiroBancoRealTests` (2, com rollback).

### E5-T03 · DbSets E5 + mapeamento · tipo: dbcontext
- **Cobre:** E5-T02. **Branch:** `feat/mod-05-e5-dbcontext` · **Commit:** `feat(mod-05): DbSets e mapeamento E5 (E5-T03)` · **Depende de:** E5-T02
- **Concluída (2026-12-26):** DbSets `MovimentosFinanceiros`, `ItensFinanceiros` e `ItemFinanceiroOperacoes` no contexto de escrita (o de leitura herda). `E5/MapeamentoE5Tests` (11, InMemory): tabelas e ordem física das PKs, mesmo id em filiais diferentes, enums/bools/anuláveis do movimento, agregado item → operações (inclusão e remoção do filho) e VALOR pela propriedade privada. A leitura de VALOR nulo no banco real já tem teste desde a E5-T02 (`E5/BancoReal`). Sem mudança de modelo: a `BaselineE5` continua valendo.

### E5-T04 · `ItemFinanceiro` CRUD + serviços de forma (RTV) · tipo: service — **dividida em T04a..T04d**
- **Cria também (vindo da E5-T02, decisão do usuário 2026-12-26):** os modelos transitórios das formas — `FormaPagamentoMov`, as 11 `FormaMovInfo*` e `TrocoDinheiro` (`analysis/E5-movimento.md §3.4`).
- **Cobre:** `VAL-E5-01..57` e as de servidor de `#E5-telas` (`VAL-E5-63..66, 68..88, 90, 91, 95..100`); `VAL-E1-11` (`[Fact]` no validador do item); `VAL-E4-42` (validação das parcelas na forma de pagamento — `ParcelaBaseLista.GetValidacaoFormaPagamento`); `OP-E5-05, 06, 08, 19..27, 42` (serviços e consultas); decidir `DÚVIDA-E5-1/2` (troco) e `DÚVIDA-E5-11` (textos das travas). **Branch:** `feat/mod-05-e5-servicos` · **Commit:** `feat(mod-05): serviços E5 + RTV (E5-T04)` · **Depende de:** E5-T03
- **Divisão (decisão do usuário, 2026-12-26):** a tarefa foi dividida em quatro, cada uma com branch e PR próprios (abaixo). Decisões do usuário: **DÚVIDA-E5-1/2 (troco)** — corrigir os dois defeitos do legado (depósito recusa só com banco inválido, com a mensagem do período; erros por linha verificados com qualquer total, com as mensagens do legado), registrados como divergência intencional; **DÚVIDA-E5-11** — as travas da alteração do lançamento manual (`VAL-E5-95..97`) viram recusas com mensagens novas descritivas, registradas na `matriz-rtv.md`.

### E5-T04a · Cadastro do item financeiro (RTV) · tipo: service
- **Cobre:** `VAL-E5-51..57`, `VAL-E1-11` (`[Fact]` no validador do item), `OP-E5-25..27`; decidir `DÚVIDA-E5-9` (texto de `ValorForaFaixa`). **Branch:** `feat/mod-05-e5-item-financeiro` · **Commit:** `feat(mod-05): cadastro do item financeiro + RTV (E5-T04a)` · **Depende de:** E5-T03
- **Concluída (2026-12-26):** `ItemFinanceiroValidador` (VAL-E5-51..57; VAL-E1-11 em `AceitaOperacao`, que o `DocumentoPersistencia` do E4 passou a usar), `ItemFinanceiroService` (OP-E5-25..27: sequencial geral `ItemFinanceiro`, auditoria, operações por filial sincronizadas), `ItemFinanceiroRepository` e o adapter só leitura `ItemFinanceiroConsulta` (tipo da classe na filial da linha, uso do item pelas 7 tabelas com FK, rótulo do enumerado). `DÚVIDA-E5-9` resolvida como proposto na análise: texto do E4 (`DocumentoValidador.MsgValorForaFaixa`). Mensagens novas (sem texto no legado): *"Classe não encontrada."* (classe inexistente na filial), *"Este item financeiro já foi utilizado e não pode ser excluído."* (OP-E5-26, antes da FK); a classe sintética usa o texto do legado *"Classe deve ser do tipo 'analítico'."* (`ValidacaoSinteticoAnalitico`). Controllers ficam na E5-T07. Testes: `E5/ItemFinanceiroServiceTests.cs` (28) e `E5/BancoReal/ItemFinanceiroConsultaBancoRealTests.cs` (3, só leitura).

### E5-T04b · Serviço e consultas do movimento (RTV) · tipo: service — **dividida em T04b1/T04b2** (decisão do usuário, 2026-12-26)
- **Cobre:** `VAL-E5-01..26`, `VAL-E5-86..88, 90, 91, 95..100`, `OP-E5-05, 06, 08, 42`; `DÚVIDA-E5-11` (textos das travas, decidido). **Branch:** `feat/mod-05-e5-servico-movimento` · **Commit:** `feat(mod-05): serviço do movimento + RTV (E5-T04b)` · **Depende de:** E5-T04a

### E5-T04b1 · Núcleo do movimento (RTV) · tipo: service
- **Cobre:** `VAL-E5-01..26`, `OP-E5-05, 06, 08`; adapter só leitura da operação do MOD-02 (tipo, natureza, cheque, investimento, lança conciliado, movimento de entidade, histórico padrão, regra de rateio). **Branch:** `feat/mod-05-e5-servico-movimento` · **Commit:** `feat(mod-05): núcleo do movimento + RTV (E5-T04b1)` · **Depende de:** E5-T04a
- **Concluída (2026-12-26):** `MovimentoFinanceiroService` — `ValidarAsync` (VAL-E5-17 e 18 dos setters sem equivalente no Validate; VAL-E5-01..16 e 20 na ordem do `Validate`; a VAL-E5-19 fica só na troca de operação, `AlterarOperacaoAsync`, porque no `Validate` o tipo da operação é a VAL-E5-08), `ValidarExclusaoAsync` (VAL-E5-21..25), `VerificarSaldoDinheiroAsync` (VAL-E5-26, só avisa), os valores padrão da edição (OP-E5-05: `NovoAsync`, `AlterarCaixaBancoAsync`, `AlterarOperacaoAsync`, `AlterarNaturezaAsync`, `AlterarNaturezaEntidadeAsync`, `AlterarLancaMovtoEntidade`), `PrepararGravacaoAsync` (OP-E5-06: histórico padrão, auditoria de inclusão e de efetivação da conciliação) e `AtualizarDocumentoAsync` (OP-E5-08). Portas `IMovimentoCadastroConsulta` (adapter SQL só leitura do MOD-02) e `IRateioMovimentoPorta` (`RateioMovimentoPendente`: recusa só com rateio informado ou operação com regra de rateio na filial, origem CaixaBanco). Mensagens novas: "Operação não encontrada.", "Movimento financeiro não encontrado." e os dois textos pendentes do rateio. Testes: `E5/MovimentoFinanceiroServiceTests` (71, InMemory) e `E5/BancoReal/MovimentoCadastroConsultaBancoRealTests` (4, só leitura).

### E5-T04b2 · Regras de servidor das telas do movimento (RTV) · tipo: service
- **Cobre:** `VAL-E5-86..88, 90, 91` e `OP-E5-42` (conciliação), `VAL-E5-98..100` (recálculo do saldo), `VAL-E5-95..97` (travas da alteração do lançamento manual — `DÚVIDA-E5-11`, decidido). **Branch:** `feat/mod-05-e5-regras-telas` · **Commit:** `feat(mod-05): regras de servidor das telas do movimento + RTV (E5-T04b2)` · **Depende de:** E5-T04b1
- **Concluída (2026-12-26):** travas do lançamento manual em `MovimentoFinanceiroService` (`ValidarTravasInclusaoAsync` — VAL-E5-96 compara com o caixa do período logado; `ValidarTravasAlteracao` — VAL-E5-95, com o rateio também travado e uma terceira mensagem nova para a entidade com movimento de entidade); conciliação em `ConciliacaoBancariaService` (filtro, consultas da OP-E5-42 — o "pendente" deixa de fora a origem NULL, como o `<>` do SQL do legado — e lista vazia); recálculo em `RecalculoSaldoFinanceiroValidador`. **Pendência:** `PermiteAlterarNaturezaMovtoCaixaBanco` é do nível Perfil (161), como o `AcaoPadraoDoctoFinanceiro` da E4-T08a: não é lido e vale desligado (padrão do legado sem valor) até o nível Perfil existir.

### E5-T04c · Formas de pagamento e troco (RTV) · tipo: service
- **Divisão (decisão do usuário, 2026-12-26):** dividida em **T04c1** (montagem da forma) e **T04c2** (validação da lista e do troco), cada uma com branch e PR próprios. A cópia de uma forma já distribuída (`Assimilar(IDistFormaPagto)`, distribuição de formas da venda/OS do faturamento) fica **pendente para o módulo que migrar a distribuição** — a T04c1 faz só a montagem pelo cadastro; os modelos já têm os campos que a cópia preenche.

### E5-T04c1 · Montagem da forma de pagamento (RTV) · tipo: service
- **Cria:** os modelos transitórios das formas — `FormaPagamentoMov`, as 11 `FormaMovInfo*` e `TrocoDinheiro` (vindos da E5-T02) — e o serviço de montagem, com os adapters de leitura do MOD-02 (forma, forma na filial, instituição na filial, `VWLCAIXABANCOUSUARIO`, `GLOENTIDADESALDO`). **Cobre:** `VAL-E5-27..31`, `OP-E5-19..24` (comportamento de `CALC-E5-09..11`; golden na E5-T05). **Branch:** `feat/mod-05-e5-formas-montagem` · **Commit:** `feat(mod-05): montagem da forma de pagamento + RTV (E5-T04c1)` · **Depende de:** E5-T04b2
- **Concluída (2026-12-26):** modelos em `Domain/Movimentos/Formas/` (um arquivo por classe do legado), cálculo do valor em `FormaPagamentoMovCalculo`, montagem em `FormaPagamentoMovService`, porta `IFormaPagamentoCadastroConsulta` com adapter SQL só leitura; enums `TipoPix`, `IndicadorParcelaCartaoCredito` e `ModoEntrada` no SharedKernel. Parâmetros `ContaCaixaPadrao`/`ContaBancoPadrao` (Filial) e `VinculaCaixaBancoUsuario` (Sistema) — níveis suportados. Caminhos que lançam no legado (forma sem linha na filial, cheque sem banco) seguem sem o dado — `analysis/E5-movimento.md` §7. Testes: `FormaPagamentoMovTests` (82 casos) e `FormaPagamentoCadastroBancoRealTests` (3, só leitura).

### E5-T04c2 · Validação das formas e do troco (RTV) · tipo: service
- **Cobre:** `VAL-E5-32..50`, `VAL-E4-42` (`ParcelaBaseLista.GetValidacaoFormaPagamento`); `DÚVIDA-E5-1/2` (troco, decidido: corrigir os dois defeitos); regra de cartão com vigência e taxa por bandeira (`RegraCartao.GetPercentualTaxa`) e parâmetros do movimento de cartão. **Branch:** `feat/mod-05-e5-formas-validacao` · **Commit:** `feat(mod-05): validação das formas e do troco + RTV (E5-T04c2)` · **Depende de:** E5-T04c1
- **Concluída (2026-12-26):** validação em `FormaPagamentoMovListaService` — formas da liquidação (`ValidarFormaPagamentoAsync`, VAL-E5-32..46, domínio só com o período Aberto), troco (`ValidarTrocoAsync`, VAL-E5-47..49, com as correções das DÚVIDA-E5-1/2) e parcelas da forma (`ValidarParcelasFormaPagamentoAsync`, VAL-E4-42 / VAL-E5-50: aviso de vencimento separado dos erros e índices das parcelas pagas com cobrança a prazo). Cartão: regra com vigência na data da liquidação e taxa por bandeira (`GetPercentualTaxaAsync`, `ValidarTaxa`); parâmetros `ObrigatorioDadosCartao`, `ControleCartaoTipo` e os três do movimento de cartão, todos de nível Filial/Sistema. A porta `IFormaPagamentoCadastroConsulta` ganhou a regra de cartão, as taxas vigentes, a taxa da bandeira e a condição de pagamento; enum `TipoControleCartao` no SharedKernel. Onde o legado lança por cadastro ausente (forma sem linha na filial, operação, condição ou entidade inexistente), o novo conta como não informado/não configurado. Testes: 50 casos em `E5/FormaPagamentoMovListaTests` + 2 no banco de dev (só leitura).

> **Divisão da E5-T04d (decisão do usuário, 2026-12-26):** as validações do pedido de transferência (T04d1) e o serviço de valores padrão da transferência (T04d2, `OP-E5-40` com `VAL-E5-84/85`), como no E4 (E4-T07a2). A E5-T07 expõe o serviço da T04d2 como endpoint. `DÚVIDA-E5-10` decidida: manter o legado (na transferência entre contas a operação do destino não é preenchida).

### E5-T04d1 · Validações da transferência entre contas (RTV) · tipo: service
- **Cobre:** `VAL-E5-63..66, 68..83` (regras de servidor da `FTransferenciaContas`: ação, domínio, data, valor, origem ≠ destino, histórico, tipos de conta e de operação por ação). **Branch:** `feat/mod-05-e5-transferencia` · **Commit:** `feat(mod-05): validações da transferência + RTV (E5-T04d1)` · **Depende de:** E5-T04c2
- **Concluída (2026-12-26):** `TransferenciaContasService` — `ValidarExecucaoAsync` (VAL-E5-63..66, 68), `ValidarContaAsync` (VAL-E5-71..77, com VAL-E3-10 nas contas de caixa), `ValidarOperacaoAsync` (VAL-E5-78..83), `ValidarConfirmacao` (VAL-E5-69, 70) e `ValidarAsync` com o pedido inteiro (`PedidoTransferencia`), parando na primeira falha na ordem da tela; enum `AcaoTransferencia`; `IContaBancariaRepository.PossuiContaVinculadaAsync` (a coluna POSSUICONTAVINCULADA da VWLCAIXABANCOUSUARIO). Conta ou operação 0 ou inexistente usa as mensagens da VAL-E5-04/05/MsgOperacaoNaoEncontrada. **Pendente:** a tela também recusava, sem mensagem, a conta não vinculada ao usuário (`GestaoFinanceiraFactory.ValidarCaixaBancoUsuario`, com o parâmetro `VinculaCaixaBancoUsuario`); a análise a chama de VAL-E3-09, mas a VAL-E3-09 é outra regra. Fica com a VAL-E5-94 (mesmo caso no lançamento manual) para o handler (E5-T06) ou a tela (E5-T09) decidir. Testes: 84 casos em `E5/TransferenciaContasTests` + 1 no banco de dev (só leitura).

### E5-T04d2 · Valores padrão da transferência (ROT) · tipo: service
- **Cobre:** `OP-E5-40`, `VAL-E5-84, 85` (contas padrão por ação, operação da origem pelo parâmetro da ação e a do destino pela operação da origem; `DÚVIDA-E5-10` mantida). **Branch:** `feat/mod-05-e5-transferencia-padrao` · **Commit:** `feat(mod-05): valores padrão da transferência + ROT (E5-T04d2)` · **Depende de:** E5-T04d1
- **Concluída (2026-12-26):** `TransferenciaContasPadraoService` — `ExecutarAsync` (validações da execução, contas padrão VAL-E5-84 e operações padrão VAL-E5-85, com as travas do caixa do período) e as trocas de campo `AlterarContaOrigemAsync`, `AlterarContaDestinoAsync` e `AlterarOperacaoOrigemAsync`, que devolvem `EstadoTransferencia`. Cada sugestão passa pelas validações da E5-T04d1, como os lookups da tela; recusada, o campo fica vazio e a mensagem vai para `Avisos`. Porta `ITransferenciaCadastroConsulta` (VWLCAIXABANCOUSUARIO e as operações derivadas de GLOOPERACAOBANCO/GLOOPERACAOCAIXA) com adapter SQL só leitura; 11 parâmetros, todos de nível Filial/Sistema. Comportamentos preservados Q22–Q26 em `analysis/E5-telas.md` §7. A E5-T07 expõe o serviço como endpoint. Testes: 42 casos em `E5/TransferenciaContasPadraoTests` + 3 no banco de dev (só leitura).

> **Divisão da E5-T05 (decisão do usuário, 2026-12-26):** o saldo do caixa/banco (T05a) e a aplicação do item financeiro (T05b). A E5-T06 depende só da T05a. **DÚVIDA-E5-3** decidida: reproduzir o legado (reduzir o valor de um movimento gravado não marca recálculo; o golden prova). **DÚVIDA-E5-4** decidida: o novo grava por parâmetro SQL, sem texto (sem notação científica); o gerador registra o texto do legado e a diferença fica anotada como correção técnica.

### E5-T05a · Saldo do caixa/banco (paridade) · tipo: parity
- **Objetivo:** `ValidadorSaldoCaixaBanco` + `CalculadoraSaldo` (conciliado × normal) + motor de saldo do caixa/banco (`SaldoCaixaHelper`: itens, saldos anteriores, linha nova, acumulação, recálculo) — golden exatos.
- **Cobre:** `CALC-E5-01..08, 24`; golden das formas `CALC-E5-09..11` (implementadas na E5-T04c); `CALC-E5-19..22` (saldo do rateio) **adiadas** para a migração do rateio do MOD-02 (`DÚVIDA-E5-8`); `DÚVIDA-E5-3/4` decididas acima; RN-05-005.
- **Branch:** `feat/mod-05-e5-paridade-saldo` · **Commit:** `test(mod-05): paridade de saldo (E5-T05a)` · **Depende de:** E5-T04d2
- **Concluída (2026-12-26):** motor puro em `Domain/Services/SaldoCaixaBancoCalculo.cs` (marcas, itens, valores, saldos posteriores, linha nova, acumulação por transação, totais da conciliação) e `RecalculoSaldoFinanceiroCalculo.cs` (recálculo a partir das linhas dos dois SQL do legado); `ISaldoCalculadora.RetornarSaldoConciliadoAnteriorAsync` (CALC-E5-24). Golden de `golden/legado/GeradorGoldenE5.cs` (13 CSV, 244 casos) em `E5/Parity`. As contas são em `double`, como no E4: a golden mostrou que 100 − 99,995 dá 0,00 no legado e 0,01 em decimal — o troco e o disponível do abatimento da E5-T04c passaram a contar em `double` pelo mesmo motivo. Comportamentos preservados Q27–Q32 em `analysis/E5-movimento.md`. **Fica para a E5-T06:** os SQL do recálculo (`GetFiltroRecalculoSaldo`, `GetSaldosPersistidos`), o `ZerarSaldoFinanceiro`, o cheque pendente, o `UPDATE`/`INSERT` de cada item (com o caso da data `MinValue`, Q27) e o teste `BancoReal` do recálculo completo.

### E5-T05b · Aplicação do item financeiro (paridade) · tipo: parity
- **Objetivo:** cálculos da aplicação do item financeiro na liquidação (`AplicacaoItemFin`, `AplicacaoItemFinLista`, `AplicacaoItemFinGeral(+Lista)`) e da contrapartida do rateio (`ContraPartidaRateioDoctoFinanceiro`) — golden exatos, consumidos pelo E6/E7.
- **Cobre:** `CALC-E5-12..18, 23`; RN-05-004.
- **Branch:** `feat/mod-05-e5-paridade-item` · **Commit:** `test(mod-05): paridade da aplicação do item financeiro (E5-T05b)` · **Depende de:** E5-T05a
- **Concluída (2026-12-26):** modelos puros em `Domain/Services/AplicacaoItemFinanceiroCalculo.cs` — `AplicacaoItemFinanceiro` (estado `recalcularItem`/`valorItemAlterado`/`ultimoValorBase`, `ValorItem`, `ValorItemCalculo`, `SetBaseCalculoItemFinanceiro`, `CalcularItemFinanceiro` com a composição de `ItemFinanceiroBase` em `double`), `AplicacaoItemFinanceiroLista` (totais e total dos itens), `AplicacaoItemFinanceiroGeral` (`AplicarValorItem`), comissão e contrapartida do rateio. A parcela em liquidação chega como `LiquidacaoItemContexto`, e a conversão de índice (CALC-E3-05) como delegate, que o E6 liga ao `ConversorIndiceService`. Golden do legado: `golden/legado/GeradorGoldenE5Item.cs` → 7 CSV (`CALC-E5-12` a `18` e `23`, 59 casos) lidos por `E5/Parity/AplicacaoItemFinanceiroParityTests`; mais 11 testes de ramos (`E5/AplicacaoItemFinanceiroCalculoTests`: índice, Q16, inclusão com valor, remoção). Q33–Q37 em `analysis/E5-item-rateio.md`. **Fica para o E6:** a lista de itens da liquidação montada a partir do documento (`Add(IDoctoItemFinanceiro)`, `AplicacaoItemFinGeralLista.AtualizarItens`), `ReverItensAplicados` (OP-E5-30) e a ligação da contrapartida ao `RateioMovto` do MOD-02 (porta pendente).

### E5-T06a · Gravação do saldo do caixa/banco + recálculo · tipo: operation
- **Objetivo:** fila de saldos da transação, gravação de cada item de saldo (UPDATE/INSERT em `FINCAIXABANCO`, `FINSALDOCAIXABANCO`, `FINCONTABANCARIA`), os SQL do recálculo (`ZerarSaldoFinanceiro`, `GetSaldosPersistidos`, `UpdateSaldoMovimentoFinanceiro`, `UpdateSaldoCaixaBanco`) sobre o motor da E5-T05a, e o `RecalcularSaldoCaixaBancoHandler`.
- **Cobre:** `OP-E5-10..13, 44` (integração + rollback; recálculo completo com `BancoReal`); VAL-E5-98..100 já da E5-T04b2; RN-05-005.
- **Branch:** `feat/mod-05-e5-saldo-persistencia` · **Commit:** `feat(mod-05): gravação do saldo + recálculo (E5-T06a)` · **Depende de:** E5-T05a
- **Concluída (2026-12-27):** `ISaldoCaixaBancoGravacao` / `SaldoCaixaBancoGravacao` (os SQL do legado com os valores por parâmetro, pelo contexto de escrita), `SaldoCaixaBancoPersistencia` (`PersistirAsync`: cada item acumulado na ordem, UPDATE da data → INSERT da linha nova → UPDATE de novo, depois as datas posteriores; `RecalcularAsync`: persistidos → zerar → movimentos → passos do motor) e `RecalcularSaldoCaixaBancoHandler` (VAL-E5-98..100, uma transação, *"Processo concluído com sucesso."*). Testes de unidade da ordem dos comandos e `E5/BancoReal/SaldoCaixaBancoBancoRealTests` (gravação nas três tabelas e recálculo sem data, com data e de um caixa, no banco de dev com transação desfeita). `ConfiguracaoServidor.Cfg.DesativaCalculoSaldo` não existe no novo (o saldo é sempre gravado). Comportamentos preservados Q38/Q39 em `analysis/E5-movimento.md`. Fica para a E5-T06b: chamar `PersistirAsync` na transação de cada movimento (`AcumuladorSaldoCaixa.Registrar`).

### E5-T06b · Handlers do movimento (incluir/alterar/excluir) · tipo: operation
- **Objetivo:** `IncluirMovimentoHandler`, `AlterarMovimentoHandler`, `ExcluirMovimentoHandler` (lançamento manual) e a implementação de `IGeradorMovimentoPeriodo` (porta do E2) — transação + rateio (porta pendente) + saldo (E5-T06a) + período; trigger do movimento conferida com teste `BancoReal`.
- **Cobre:** `OP-E5-01..03, 09, 14..18, 43` (integração + rollback; `OP-E5-14` com `BancoReal`); `OP-E5-32..35, 45` como porta pendente (D2); `DÚVIDA-E5-5` (um comando por movimento) e `DÚVIDA-E5-12` (indicador de confirmação do saldo no comando) — decisões do usuário, 2026-12-27; RN-05-004, RN-05-005.
- **Branch:** `feat/mod-05-e5-handlers` · **Commit:** `feat(mod-05): handlers do movimento + ROT (E5-T06b)` · **Depende de:** E5-T06a
- **Concluída (2026-12-27):** `MovimentoFinanceiroPersistencia` (`GravarAsync`: movimento de entidade/adiantamento recusados como porta pendente → `Validate` → rateio gravado recusado no gravado → `OnBeforeExecutarPersistir` → sequencial por filial `"MovimentoFinanceiro"` com a origem própria → um `SaveChanges` por movimento (DÚVIDA-E5-5) → linha Dinheiro do período (OP-E5-15) → saldo no acumulador; `ExcluirAsync`: rateio gravado recusado → `ValidarExclusaoMovtoFinanceiro` (cheque emitido sempre, OP-E5-09) → linhas do período geradas pelo movimento → saldo subtraído → DELETE; `AplicarPeriodoNovoAsync` = `Factory.SetMovimentoPeriodo`). Handlers `IncluirMovimentoHandler`, `AlterarMovimentoHandler` (só histórico, documento e entidade — VAL-E5-95) e `ExcluirMovimentoHandler`, cada um numa transação com o saldo gravado antes do commit; `ConfirmarSaldo` no comando (DÚVIDA-E5-12): sem ele, a VAL-E5-26 volta no campo `ConfirmarSaldo` com o texto da tela (valor e saldo em `###,###,###,##0.00`). `GeradorMovimentoPeriodo` substitui o `GeradorMovimentoPeriodoPendente` do E2 (OP-E5-16). Testes: `E5/MovimentoHandlersTests` (22) e `E5/BancoReal/MovimentoHandlersBancoRealTests` (inclusão com saldo, trigger no UPDATE e no DELETE, rollback quando o saldo falha — no banco de dev com transação desfeita). OP-E5-32..35, 45 seguem como porta pendente do rateio (D2).

### E5-T06c · Conciliação e transferência · tipo: operation
- **Objetivo:** `ConciliarMovimentoHandler` (1 e em lote) e handler de transferência entre contas (E5-T01c), sobre os handlers da E5-T06b.
- **Cobre:** `OP-E5-04, 07, 39, 41` (integração + rollback; `OP-E5-39`, `41` com `BancoReal`); Q27 — desconciliar sem a data da conciliação anterior é recusado com mensagem (decisão do usuário, 2026-12-27); `OP-E5-36, 37` (motor do saldo do rateio) **adiados** para a migração do rateio do MOD-02, onde também se decide a `DÚVIDA-E5-6` (decisão do usuário, 2026-12-26).
- **Branch:** `feat/mod-05-e5-conciliacao-transferencia` · **Commit:** `feat(mod-05): conciliação e transferência + ROT (E5-T06c)` · **Depende de:** E5-T06b
- **Concluída (2026-12-27):** `MovimentoFinanceiroPersistencia.ConciliarAsync` (OP-E5-04: estado igual ao gravado não grava; desconciliar guarda a `DataConciliacaoAnterior` = data gravada e, sem ela, recusa com a mensagem da Q27; só as colunas da conciliação — `CONCILIADO`, `DATACONCILIACAO` = data ou NULL e a efetivação ou a desconciliação com data/hora/usuário — num comando por movimento; saldo conciliado no acumulador). A gravação comum (`GravarAsync`) também recusa o desconciliado sem data anterior (Q27). `ConciliarMovimentoHandler`: `ExecutarLoteAsync` (OP-E5-41: VAL-E5-86..88 e 90, movimento de outra conta recusado como não encontrado, uma transação para a lista e o saldo) e `ExecutarAsync` (um movimento, pela mesma gravação, com a conta dele) — a matriz ROT chamava a lista de `ConciliarLoteHandler`; ficou como método do mesmo handler, como diz o objetivo desta tarefa. `TransferirHandler` (OP-E5-39: VAL-E5-63..83 → origem e destino montados pelos setters da tela, caixa/banco e operação (OP-E5-05), com data, valor, documento e histórico do pedido → VAL-E5-26 → origem Devedora → destino por `AssimilarTransferenciaDestinoAsync` (OP-E5-07, Credora) → uma transação: origem e, só se gravou, destino (Q19) → saldo). Testes: 18 de unidade e 5 `BancoReal` (lote conciliado e desconciliado, falha num movimento da lista desfaz os anteriores, transferência entre caixas com o saldo dos dois, falha no destino desfaz a origem). Nenhuma FK nova de outro módulo: `IDGLOUSUARIODESCONCILIACAO`/`IDGLOUSUARIOEFETIVACAOCONCILIACAO` → `GLOUSUARIO` já é a PX-10.

> **Divisão da E5-T07 (decisão do usuário, 2026-12-27):** movimento, item financeiro e recálculo (T07a); conciliação e transferência (T07b). A listagem dos movimentos pela view `VWLMOVIMENTOFINANCEIRO` (a da `FMovimentoCaixaBanco`, `MovimentoFinanceiroConsulta`) e os valores padrão do movimento por um POST por ação (como no E4) entram na T07a — decisões do usuário, 2026-12-27.

### E5-T07a · Controllers do movimento, item financeiro e recálculo + `contracts/movimento.md` · tipo: contract
- **Cobre:** listagem paginada (view `VWLMOVIMENTOFINANCEIRO`) e detalhe do movimento; incluir/alterar/excluir (`OP-E5-01..03, 43`, com a confirmação do saldo — DÚVIDA-E5-12); valores padrão da edição (`OP-E5-05, 06`) por `POST movimento/edicao/{ação}`, sem gravar; a atualização só do documento (`OP-E5-08`) fica sem rota — é chamada pelos processos donos; cadastro do item financeiro (`OP-E5-25..27`); recálculo do saldo (`OP-E5-44`).
- **Branch:** `feat/mod-05-e5-controllers-movimento` · **Commit:** `feat(mod-05): controllers do movimento e item financeiro (E5-T07a)` · **Depende de:** E5-T06c
- **Concluída (2026-12-27):** `MovimentoController` — `GET paginado` (SQL só-leitura na view `VWLMOVIMENTOFINANCEIRO`, `MovimentoFinanceiroListaConsulta`, paginação em memória; Q28: sem processo de origem o movimento não aparece, pelo `INNER JOIN` da view), `GET {id}`, `POST`/`PUT {id}`/`DELETE {id}` sobre os handlers da E5-T06b (a confirmação do saldo volta como 400 no campo `ConfirmarSaldo` — DÚVIDA-E5-12), `POST edicao/{novo|caixa-banco|operacao|natureza|natureza-entidade|lanca-movto-entidade}` sobre o `MovimentoFinanceiroService` (sem gravar) e `POST recalculo-saldo` (OP-E5-44). `ItemFinanceiroController` — CRUD sobre o serviço da E5-T04a. Contrato em `contracts/movimento.md`. Testes: 18 dos controllers do movimento (handlers reais, InMemory), 5 do controller do item e 2 `BancoReal` da listagem (colunas e filtros; Q28). Nenhuma FK nova de outro módulo.

### E5-T07b · Controllers da conciliação e da transferência · tipo: contract
- **Cobre:** consultas e gravação da conciliação (`OP-E5-41, 42`, CALC-E5-24); valores padrão da transferência (`OP-E5-40`, `VAL-E5-84, 85`) e execução (`OP-E5-39`); completa o `contracts/movimento.md`.
- **Branch:** `feat/mod-05-e5-controllers-conciliacao` · **Commit:** `feat(mod-05): controllers da conciliação e transferência (E5-T07b)` · **Depende de:** E5-T07a
- **Concluída (2026-12-27):** `ConciliacaoController` — `GET conciliados`/`a-conciliar` (OP-E5-42), `POST totais` (CALC-E5-24, `ConciliacaoTotaisService`: saldo conciliado anterior + marcados pelo valor de conciliação, sem gravar), `POST` (lote, OP-E5-41) e `POST movimento/{id}` (OP-E5-04). `TransferenciaController` — `POST edicao/{executar|conta-origem|conta-destino|operacao-origem|operacao-destino}` (OP-E5-40, VAL-E5-84/85; o lookup da operação do destino virou `TransferenciaContasPadraoService.AlterarOperacaoDestinoAsync`, `lookupEditParaOperacao_BizObjectLoaded` 153-160 → VAL-E5-81..83) e `POST` (OP-E5-39). Contrato completo em `contracts/movimento.md`. Testes: 9 da conciliação e da execução da transferência (handlers reais, InMemory) e 5 dos valores padrão da transferência. Nenhuma FK nova de outro módulo.

### E5-T08 · Migration E5 · tipo: migration
- **Branch:** `feat/mod-05-e5-migration` · **Commit:** `setup(mod-05): migration E5 (E5-T08)` · **Depende de:** E5-T03
- **Nota (2026-12-26):** a `BaselineE5` foi antecipada para a E5-T02. Aqui só entra migration se as T03..T07 mudarem o modelo; senão a tarefa fecha só com o registro, como a E4-T10.
- **Concluída (2026-12-27) sem migration nova:** depois da `BaselineE5` (`943ba47`, E5-T02) só a E5-T03 (`ffeacde`) mexeu em mapeamento ou DbContext, e as T04..T07 não alteraram o modelo. Os 24 testes `MigrationBaseline*` passam, inclusive o guarda `HasPendingModelChanges` = falso. Só este registro foi commitado.

### E5-T09 · Telas do caixa/banco · tipo: frontend
- **Objetivo:** `spec-generator` + `migrate-crud` das telas analisadas na E5-T01c (lançamento manual, transferência entre contas, conciliação bancária, recálculo do saldo): sugestões de conta e operação por ação, rótulos, travas de campo e confirmações que o legado faz só na tela. Pode ser dividida ao escrever as specs, como a E4-T09.
- **Cria:** `docs/spec_f*.md` (uma por tela) + telas React + `schema.test.ts`.
- **Cobre:** destinos de frontend de `VAL-xx#E5` / `OP-xx#E5`, em especial os só de tela: `VAL-E5-62, 67, 89, 92, 93, 94`, a confirmação do saldo (`VAL-E5-26`) e a do recálculo; Q17.
- **Dividida (decisão do usuário, 2026-12-27)** em T09a, T09b e T09c, uma spec, uma branch e um PR por tarefa; cada spec é aprovada antes do código. A tela do rateio financeiro (`FMovimentoRateioFinanceiro`, `OP-E5-45`) fica fora: depende do rateio do MOD-02 (D2).

### E5-T09a · Tela do lançamento manual · tipo: frontend
- **Objetivo:** `docs/spec_fmovimentocaixabanco.md` (Padrão A: lista pela `VWLMOVIMENTOFINANCEIRO`, Novo/Alterar/Excluir) + tela React + `schema.test.ts`. Valores padrão por `movimento/edicao/*`, travas da alteração (`VAL-E5-95..97`), confirmação do saldo (`VAL-E5-26`), aviso do caixa não vinculado (`VAL-E5-94`), rateio só com `UsaClasse`/`UsaCentroCusto` (Q17, porta pendente).
- **Branch:** `feat/mod-05-e5-frontend-lancamento` · **Commit:** `feat(mod-05): tela do lançamento manual (E5-T09a)` · **Depende de:** E5-T07b
- **Concluída (2026-12-27):** spec `docs/spec_fmovimentocaixabanco.md` v1.0 aprovada; tela `pages/Financeiro/FMovimentoCaixaBanco` (Padrão A, rota `/financeiro/movimentocaixabanco`) com abas Principal/Cheque/Complemento, valores padrão por `edicao/*`, travas da alteração (UI-M10) e confirmação do saldo (extensão `getConfirmacaoAposErro` do `useCrudListState`). Backend: FM-B1 (`edicao/novo` aplica período e caixa do período), FM-B2 (`lookups/operacoes?tipoOperacao=`), FM-B3 (`edicao/caixa-banco` confere vínculo e período), `GET movimento/{id}/cheque-emitido`; Q29 (Conciliado só leitura). Testes: 17 Vitest + unidade/BancoReal do backend. Nenhuma FK nova de outro módulo.

### E5-T09b0 · Cadastro de Operação (MOD-02, Regra 18) · tipo: frontend + backend
- **Objetivo:** migrar o cadastro de Operação (`GLOOPERACAO` e tabelas da operação: `GLOOPERACAOFILIAL`, `GLOOPERACAOCAIXA`, `GLOOPERACAOBANCO`, …) a partir de `aplicativo.acesso.global/FOperacao.cs` (6.032 l): entidade, mapping, serviço, endpoint e tela, com spec `docs/spec_foperacao.md` aprovada antes do código. Resolve a PX-03. Por ser grande, a spec propõe a divisão em subtarefas.
- **Por quê:** Regra 18 (decisão do usuário, 2026-12-27) — a transferência usa da operação o tipo, o histórico padrão e as operações derivadas; o cadastro tem de existir antes da tela. Usuário (PX-10) e Empresa/Filial (PX-09) ficam como exceção registrada: vêm do login e são usados por quase todas as tabelas.
- **Escopo e divisão (decisão do usuário, 2026-12-28):** base + abas financeiras. Pela Regra 18, antes da Operação vêm os
  cadastros que ela usa e que faltam. Cada subtarefa tem spec aprovada antes do código, branch e PR próprios:
  - **E5-T09b0a — Histórico padrão** (`GLOHISTORICOPADRAO`, `FHistoricoPadrao`, 398 l; resolve a PX-05) · branch `feat/mod-02-historico-padrao`.
    **Concluída (2026-12-28):** spec `docs/spec_fhistoricopadrao.md` v1.0 aprovada (HP-B1 catálogo estático, HP-D1 exclusão
    em uso recusada, HP-D2 frota 878/1438; Regra 19: `IDPROCESSO` como `int?`, lista pelo banco e VAL-HP-04). Backend no
    AcessoGlobal (`/api/HistoricoPadrao`) e tela `pages/AcessoGlobal/FHistoricoPadrao` (rota `/acesso-global/historicopadrao`).
  - **E5-T09b0b — Tipo de documento** (`GLOTIPODOCUMENTO`, `FTipoDocumento`, 268 l; resolve a PX-02, origem do incidente) · branch `feat/mod-02-tipo-documento`.
    **Concluída (2026-12-28):** spec `docs/spec_ftipodocumento.md` v1.0 aprovada (TD-B1 sequencial do tipo na transação,
    TD-D1 exclusão em uso recusada, TD-D2 sequencial iniciado não desliga; Regra 19: as 4 disponibilidades conferidas,
    lista pelo banco e VAL-TD-05). Backend no AcessoGlobal (`/api/TipoDocumento`; `ISequencialManutencao` no framework;
    conferência de uso genérica `ITabelaReferencias`) e tela `pages/AcessoGlobal/FTipoDocumento` (rota `/acesso-global/tipodocumento`).
  - **E5-T09b0c0 — Índice econômico** (`GLOINDICEECONOMICO`, `FIndiceEconomico`, 346 l, rotina 36; resolve a PX-06) · branch
    `feat/mod-02-indice-economico`. Criada antes da T09b0c pela Regra 18 (decisão do usuário, 2026-12-28).
    **Concluída (2026-12-28):** spec `docs/spec_findiceeconomico.md` v1.0 aprovada (IE-D1 exclusão em uso recusada, sem
    contar os valores do próprio índice; IE-D2 tela de valores → RV-27; Regra 19: tipo/correção/modo como `int?`, listas pelo
    banco, o 0 do "Real" aceito como "não informado"). Backend no AcessoGlobal (`/api/IndiceEconomico`) e tela
    `pages/AcessoGlobal/FIndiceEconomico` (rota `/acesso-global/indiceeconomico`).
  - **E5-T09b0c1 — Componente `Lookup` (campo de FK, F1)** · branch `feat/front-componente-lookup`. Criada antes da T09b0c
    (decisão do usuário, 2026-12-28): **Regra 20** — todo campo de FK usa o componente. **Concluída (2026-12-28):** spec
    `docs/spec_componente_lookup.md` v1.0 aprovada (LK-D1: o botão Info abre em Alterar; LK-D2: F1b da Entidade logo
    depois). `components/common/Lookup/` (campo, botão ⓘ/F5 que abre o cadastro da FK em diálogo, Novo volta selecionado,
    catálogo com 23 tipos); gravação compartilhada `components/crud/persistirCadastro.ts`; troca em Documento, Lançamento
    manual, Consulta de parcelas, Caixa/banco e Condição de pagamento (grupo e formas eram `Select`).
  - **E5-T09b0c2 — Entidade: abas de papel e defeito dos papéis (F1b, RV-29)** · spec `docs/spec_fentidade_lookup.md` (aprovada
    2026-12-28). A análise mostrou que as abas de papel não eram gravadas pelo servidor: os campos saíram da tela, com aviso
    "em migração" (EL-02); cada aba volta com o backend do papel (RV-31..RV-37). Corrigido o defeito que zerava a linha do papel
    ao gravar a entidade (EL-01) e o envio das marcas agência / instituição financeira / intermediador com nomes errados.
    Caixa dos Papéis sem fundo fixo (EL-04). Situação e recado da entidade (F3) ficam para o papel Cliente (RV-31).
    Branch `feat/front-entidade-lookup`. **Concluída.**
  - **E5-T09b0c — Tela do Item financeiro** (`FItemFinanceiro`; o backend é da E5-T04a) · branch `feat/mod-05-e5-frontend-item-financeiro`.
    Usa o `Lookup` (Regra 20). Decisões do usuário (2026-12-28, Regra 18): **Operação** entra como exceção registrada (RV-28) — escolhida pela busca
    que já existe no financeiro; o ciclo Item financeiro ↔ Operação (aba Movimento cartão) se resolve na E5-T09b0d. **Classe
    financeira** (aba Disponibilidade, parâmetro UsaClasse) é exceção até o épico do rateio (RR-10). Depende de: T09b0c0, T09b0c2.
  - **E5-T09b0d — Operação: parte geral, filial e as 9 abas financeiras** (Caixa, Banco, Contas a receber, Contas a pagar,
    Cheque recebido, Liquidação a receber e a pagar, Movimento cartão, Liquidação do movimento cartão); a spec propõe a
    subdivisão · branch `feat/mod-02-operacao`. Depende de: T09b0a, T09b0b, T09b0c.
- **Fora do escopo, com dono:** as abas dos outros módulos (Estoque, Venda, Compra, Folha, Entrada venda, Saída compra,
  Produção, Contrato, Transporte, NFS-e) entram quando cada módulo for migrado; como cada aba é uma tabela própria
  (`GLOOPERACAO<TIPO>`), gravar a parte geral não mexe nelas. **Exceções da Regra 18** (decisão do usuário): Regra de
  rateio (`GLOOPERACAOFILIAL.IDGLOREGRARATEIO`, vem no épico do rateio, logo depois), Modelo de impressão (PX-15) e
  Tributo (PX-13, MOD-07) — os campos ficam só leitura, com o valor gravado preservado, até o cadastro chegar.
- **Depois:** o épico do rateio (decisão do usuário, 2026-12-27), antes de voltar à E5-T09b e antes do E6; checklist na lista RR.

### E5-T09b · Tela da transferência entre contas · tipo: frontend
- **Objetivo:** `docs/spec_ftransferenciacontas.md` (Padrão C) + tela React + `schema.test.ts`. As 8 ações com rótulos e filtros por ação, valores padrão por `transferencia/edicao/*`, aviso de data futura (`VAL-E5-67`), confirmação do saldo (`VAL-E5-26`).
- **Branch:** `feat/mod-05-e5-frontend-transferencia` · **Commit:** `feat(mod-05): tela da transferência entre contas (E5-T09b)` · **Depende de:** E5-T09a, E5-T09b0 (Regra 18)
- **Situação (2026-12-27):** spec `docs/spec_ftransferenciacontas.md` v1.0 aprovada (FT-B1, FT-B2); código parado até a E5-T09b0.

### E5-T09c · Telas da conciliação e do recálculo · tipo: frontend
- **Objetivo:** `docs/spec_fconciliacaobancaria.md` e `docs/spec_frecalculosaldofinanceiro.md` (Padrão C) + telas React + `schema.test.ts`. Conciliação: filtro, grade com marcação, totais pelo servidor (`CALC-E5-24`), mensagens de grade (`VAL-E5-89, 92, 93`), Q18. Recálculo: filtros (`VAL-E5-98..100`), confirmação de que pode demorar, Q20.
- **Branch:** `feat/mod-05-e5-frontend-conciliacao` · **Commit:** `feat(mod-05): telas da conciliação e do recálculo (E5-T09c)` · **Depende de:** E5-T09b

---

## Épico E6 — Liquidação

### E6-T01 · Análise de `Liquidacao.cs` + `OperacaoDocumentoBase` · tipo: analysis
- **Objetivo:** `legacy-operation-audit` + `legacy-calc-parity` cobrindo `ValidarLiquidacao`, `PersistirLiquidacao`, `AtualizarRateio`, `CriarItemFinanceiroLista`; ordem exata de persistência de `plan.md §5`.
- **Cria:** `analysis/E6-liquidacao.md`, `matriz-rtv.md#E6`, `matriz-rot.md#E6` (OP-Liquidar), `golden/CALC-E6-*.md`.
- **Cobre:** RN-05-001, RN-05-003, RN-05-020.
- **Branch:** `feat/mod-05-e6-analise` · **Commit:** `docs(mod-05): análise de Liquidação (E6-T01)` · **Depende de:** E5-T08

### E6-T02 · Entidades + mappings E6 · tipo: domain
- **Objetivo:** `Liquidacao` (não tem tabela própria — opera sobre `FinMovimento`/`FinLiquidacaoFormaMovimento`), `LiquidacaoFormaMovimento` (PK 3 col.).
- **Cobre:** E6-T01. **Branch:** `feat/mod-05-e6-entidades` · **Commit:** `feat(mod-05): entidades e mappings E6 (E6-T02)` · **Depende de:** E6-T01

### E6-T03 · DbSets + mapeamento E6 · tipo: dbcontext
- **Branch:** `feat/mod-05-e6-dbcontext` · **Commit:** `feat(mod-05): DbSets e mapeamento E6 (E6-T03)` · **Depende de:** E6-T02

### E6-T04 · Serviço de simulação + RTV · tipo: service
- **Objetivo:** `LiquidacaoSimulacaoService` (`parcelas-abertas`, `simular` de `contracts/liquidacao.md`); 1 `[Fact]` por `VAL-xx#E6` (soma de formas = líquido, período aberto, forma habilitada).
- **Cobre:** `VAL-xx#E6`; do E5: `VAL-E5-58..61` e `OP-E5-28..31` (aplicação do item na liquidação); RN-05-003.
- **Branch:** `feat/mod-05-e6-simulacao` · **Commit:** `feat(mod-05): simulação de liquidação + RTV (E6-T04)` · **Depende de:** E6-T03

### E6-T05 · Paridade de cálculo de liquidação · tipo: parity
- **Cobre:** `CALC-xx#E6`; do E5: `CALC-E5-12..18` (golden da E5-T05b); RN-05-020. **Branch:** `feat/mod-05-e6-paridade` · **Commit:** `test(mod-05): paridade de cálculo de liquidação (E6-T05)` · **Depende de:** E6-T04

### E6-T06 · `LiquidarParcelaHandler` (ROT) · tipo: operation
- **Objetivo:** 1 transação; ordem de persistência de `plan.md §5`; integração com cheque recebido (E9) via porta/interface; teste integração + rollback por `OP-xx#E6`.
- **Cobre:** todas as `OP-xx#E6`; `OP-E4-23..25` (movimento da parcela na liquidação — entidade e mapping vêm do E4) e `CALC-E4-21..25` reusadas; resolver `DÚVIDA-E4-7/8`; RN-05-001, RN-05-002, RN-05-005.
- **Constituição:** Artigo VII.1/VII.2/VII.3.
- **Branch:** `feat/mod-05-e6-handler` · **Commit:** `feat(mod-05): LiquidarParcelaHandler + ROT (E6-T06)` · **Depende de:** E6-T05

### E6-T07 · Controller E6 · tipo: contract
- **Cobre:** `contracts/liquidacao.md`. **Branch:** `feat/mod-05-e6-controller` · **Commit:** `feat(mod-05): controller de liquidação (E6-T07)` · **Depende de:** E6-T06

### E6-T08 · Frontend Liquidação (Padrão C — 1ª tela de operação do projeto) · tipo: frontend
- **Objetivo:** (1) criar a base de frontend de operação `src/components/operacao/BaseOperacaoConfig.tsx` + `src/hooks/useOperacaoState.ts` conforme `.agents/skills/migrate-crud/references/padrao-c-operacao.md §4`; (2) completar `docs/spec_fliquidacaodocumento.md` (RTV de composição via `legacy-validation-audit`; efeitos já em `matriz-rot.md#E6`); (3) `src/pages/Financeiro/FLiquidacaoDocumento/` (seleção de parcelas, formas múltiplas com modal por tipo, rateio, troco, barra de resumo com `Diferença`, `simular` antes de `executar`) + `schema.test.ts`. Sem Novo/Excluir.
- **Cobre:** `VAL-xx#E6` de composição (efeitos ficam na ROT/backend — E6-T06).
- **Constituição:** Lei 4 (sem hardcode no hook), Lei 10.
- **Branch:** `feat/mod-05-e6-frontend` · **Commit:** `feat(mod-05): base de operação + tela de Liquidação React (E6-T08)` · **Depende de:** E6-T07

---

## Épico E7 — Estorno de Liquidação

### E7-T01 · Análise de `LiquidacaoEstorno.cs` (2617) + `LiquidacaoEstornoFormaPagto` (1074) · tipo: analysis
- **Objetivo:** `legacy-operation-audit`; documentar diferenças para a liquidação normal; `ValidarRateio`, `ValidarDominio`, `ExecutarPersistir`.
- **Cria:** `analysis/E7-estorno.md`, `matriz-rtv.md#E7`, `matriz-rot.md#E7`.
- **Cobre:** RN-05-002, RN-05-009.
- **Branch:** `feat/mod-05-e7-analise` · **Commit:** `docs(mod-05): análise de LiquidacaoEstorno (E7-T01)` · **Depende de:** E6-T08

### E7-T02 · Entidades + mappings E7 · tipo: domain
- **Cobre:** E7-T01. **Branch:** `feat/mod-05-e7-entidades` · **Commit:** `feat(mod-05): entidades e mappings E7 (E7-T02)` · **Depende de:** E7-T01

### E7-T03 · DbSets + mapeamento E7 · tipo: dbcontext
- **Branch:** `feat/mod-05-e7-dbcontext` · **Commit:** `feat(mod-05): DbSets e mapeamento E7 (E7-T03)` · **Depende de:** E7-T02

### E7-T04 · `EstornarLiquidacaoHandler` (ROT) + RTV + paridade · tipo: operation
- **Objetivo:** inverso de `OP-Liquidar` — reabre parcela, ajusta saldo/período, valida domínio; testes integração + rollback + golden por `OP-xx#E7`/`VAL-xx#E7`/`CALC-xx#E7`.
- **Cobre:** todas as `OP-xx#E7`, `VAL-xx#E7`, `CALC-xx#E7`; `OP-E4-23/24` no estorno, `OP-E4-11` + `VAL-E4-44` (remoção do documento do cartão no estorno) e a geração do documento do cartão de `OP-E4-16` (`CALC-E4-08`); do E5: `OP-E5-38` + `CALC-E5-23` (contrapartida do rateio no cartão, porta pendente); RN-05-009.
- **Branch:** `feat/mod-05-e7-handler` · **Commit:** `feat(mod-05): EstornarLiquidacaoHandler + ROT/RTV (E7-T04)` · **Depende de:** E7-T03

### E7-T05 · Controller + `contracts/estorno.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e7-contrato` · **Commit:** `feat(mod-05): contrato, controller e migration E7 (E7-T05)` · **Depende de:** E7-T04

---

## Épico E8 — Reversão

### E8-T01 · Análise de `Reversao.cs` (1985) · tipo: analysis
- **Objetivo:** `ValidarOrigemGerador`, `GerarRateioItemFinanceiro`, `ValidarRateio`, `PersistirRateio`, `ExecutarPersistir`, `PersistirCorrecaoRateioReversao`.
- **Cria:** `analysis/E8-reversao.md`, `matriz-rtv.md#E8`, `matriz-rot.md#E8`.
- **Cobre:** RN-05-004, RN-05-010.
- **Branch:** `feat/mod-05-e8-analise` · **Commit:** `docs(mod-05): análise de Reversão (E8-T01)` · **Depende de:** E7-T05

### E8-T02 · Entidades + mappings + DbSets E8 · tipo: domain
- **Objetivo:** `Reversao`, `ReversaoDoctoParcela`, `ReversaoItemFinanceiro`, `AplicacaoItemFinReversao` + mappings + DbSets + teste de mapeamento.
- **Cobre:** E8-T01. **Branch:** `feat/mod-05-e8-entidades` · **Commit:** `feat(mod-05): entidades/mappings/DbSets E8 (E8-T02)` · **Depende de:** E8-T01

### E8-T03 · `ReverterHandler` (ROT) + RTV + paridade · tipo: operation
- **Objetivo:** lançamento espelho + correção de rateio; testes por `OP-xx#E8`/`VAL-xx#E8`/`CALC-xx#E8`.
- **Cobre:** todas as `OP-xx#E8`, `VAL-xx#E8`, `CALC-xx#E8`; geração do documento pela reversão (`OP-E4-16`); RN-05-010.
- **Branch:** `feat/mod-05-e8-handler` · **Commit:** `feat(mod-05): ReverterHandler + ROT/RTV (E8-T03)` · **Depende de:** E8-T02

### E8-T04 · Controller + `contracts/reversao.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e8-contrato` · **Commit:** `feat(mod-05): contrato, controller e migration E8 (E8-T04)` · **Depende de:** E8-T03

---

## Épico E9 — Cheques

### E9-T01 · Análise (RTV/ROT + máquina de estados) · tipo: analysis
- **Objetivo:** `legacy-*-audit` em `ChequeRecebido` (1105), `ChequeRecebidoMovto` (1692), `ChequeEmitidoMovto` (1667), `TalaoCheque` (1103), `Cheque` (460), `SuprimentoCheque`, `MotivoDevolucaoCheque`, `ChequeEmitidoMovtoUpdate`. **Máquina de estados `SituacaoCheque`** (custódia/depósito/compensação/devolução por alínea/repasse/cancelamento). PK de `FINCHEQUERECEBIDOMOVTO` com **filial 1º**; `FINTALAOCHEQUE` PK 3 col.
- **Cria:** `analysis/E9-cheques.md`, `matriz-rtv.md#E9`, `matriz-rot.md#E9` (+ máquina de estados).
- **Cobre:** RN-05-011.
- **Branch:** `feat/mod-05-e9-analise` · **Commit:** `docs(mod-05): análise de Cheques + máquina de estados (E9-T01)` · **Depende de:** E8-T04

### E9-T02 · Entidades + mappings + DbSets E9 · tipo: domain
- **Objetivo:** entidades de `Domain/Cheques/` (`Cheque` como VO/owned), agregados `ChequeRecebido`→`ChequeRecebidoMovto[]`, `ChequeEmitidoMovto`, `TalaoCheque` (folhas), `MotivoDevolucaoCheque` (global) + mappings + DbSets + teste de mapeamento.
- **Cobre:** E9-T01; RN-05-011.
- **Branch:** `feat/mod-05-e9-entidades` · **Commit:** `feat(mod-05): entidades/mappings/DbSets E9 (E9-T02)` · **Depende de:** E9-T01

### E9-T03 · `MotivoDevolucaoCheque` + `TalaoCheque` (CRUD + RTV) · tipo: service
- **Cobre:** `VAL-xx#E9` de cadastro. **Branch:** `feat/mod-05-e9-cadastros` · **Commit:** `feat(mod-05): cadastros de cheque + RTV (E9-T03)` · **Depende de:** E9-T02

### E9-T04 · Handlers de movimento de cheque (ROT) · tipo: operation
- **Objetivo:** `MovimentarChequeRecebidoHandler` (custódia/depósito/devolução/repasse/baixa), `MovimentarChequeEmitidoHandler` (emissão/compensação/cancelamento), `SuprimentoChequeHandler`, `RenumeracaoChequeEmitidoHandler` — transição de estado + `MovtoFinanceiroCheque` + saldo. Testes integração + rollback por `OP-xx#E9`.
- **Cobre:** todas as `OP-xx#E9`, `VAL-xx#E9` de movimento; RN-05-011.
- **Branch:** `feat/mod-05-e9-handlers` · **Commit:** `feat(mod-05): handlers de movimento de cheque + ROT (E9-T04)` · **Depende de:** E9-T03

### E9-T05 · Controllers + `contracts/cheques.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e9-contrato` · **Commit:** `feat(mod-05): contrato, controllers e migration E9 (E9-T05)` · **Depende de:** E9-T04

### E9-T06 · Frontend Cheques (recebido/emitido/movimento/consulta) · tipo: frontend
- **Objetivo:** specs de tela (`FChequeRecebido`/`FChequeEmitido` = Padrão A cadastro; `FMovimentoChequeRecebido`/`FMovimentoChequeEmitido` = **Padrão C** operação de movimento; `FChequeConsulta*` = consulta), depois `src/pages/Financeiro/F{ChequeRecebido,ChequeEmitido,MovimentoChequeRecebido,MovimentoChequeEmitido,ChequeConsulta*}/` + `schema.test.ts`. Reusa `BaseOperacaoConfig` criada em E6-T08. **Escopo CLR-07** (talão/suprimento/impressão fora).
- **Cobre:** `VAL-xx#E9` visuais.
- **Branch:** `feat/mod-05-e9-frontend` · **Commit:** `feat(mod-05): telas de Cheques React (E9-T06)` · **Depende de:** E9-T05

---

## Épico E10 — Adiantamentos e Acertos

### E10-T01 · Análise de `AdtoAcerto.cs` (1527) + `Adiantamento.cs` (749) · tipo: analysis
- **Objetivo:** `Adiantamento` = CRUD; `AdtoAcerto` = **operação** (CLR-12) — `ExecutarPersistir/Excluir`, `AtualizarRateio`, distribuição.
- **Cria:** `analysis/E10-adiantamento.md`, `matriz-rtv.md#E10`, `matriz-rot.md#E10`, `golden/CALC-E10-*.md`.
- **Cobre:** RN-05-012.
- **Branch:** `feat/mod-05-e10-analise` · **Commit:** `docs(mod-05): análise de Adiantamento/Acerto (E10-T01)` · **Depende de:** E9-T06

### E10-T02 · Entidades + mappings + DbSets E10 · tipo: domain
- **Objetivo:** `Adiantamento`, `AdtoAcerto`, `AdtoAcertoDistribuicao`(+Rateio), `AdtoAcertoMovto`, `AdtoLanctoEntidade`.
- **Cobre:** E10-T01. **Branch:** `feat/mod-05-e10-entidades` · **Commit:** `feat(mod-05): entidades/mappings/DbSets E10 (E10-T02)` · **Depende de:** E10-T01

### E10-T03 · `AdiantamentoService` (CRUD + RTV) · tipo: service
- **Cobre:** `VAL-xx#E10`. **Branch:** `feat/mod-05-e10-servico` · **Commit:** `feat(mod-05): serviço de Adiantamento + RTV (E10-T03)` · **Depende de:** E10-T02

### E10-T04 · `AcertarAdiantamentoHandler` (ROT) + paridade · tipo: operation
- **Objetivo:** distribui saldo, rateio, movimento, participa do período; testes integração + rollback + golden por `OP-xx#E10`/`CALC-xx#E10`.
- **Cobre:** todas as `OP-xx#E10`, `CALC-xx#E10`; RN-05-012.
- **Branch:** `feat/mod-05-e10-handler` · **Commit:** `feat(mod-05): AcertarAdiantamentoHandler + ROT (E10-T04)` · **Depende de:** E10-T03

### E10-T05 · Controllers + `contracts/adiantamentos.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e10-contrato` · **Commit:** `feat(mod-05): contrato, controllers e migration E10 (E10-T05)` · **Depende de:** E10-T04

---

## Épico E11 — DRE, Projeção e Seleção

### E11-T01 · Análise DRE + `SelecaoDocumento` (1226) + Projeção · tipo: analysis
- **Objetivo:** `DRE`/`DRETitulo`/`DRETituloClasse`/`DRETituloOperacao` (apuração), `SelecaoDocumento` (serviço de seleção em lote — CLR-06), `ProjecaoFluxoCaixa`(+Lacto). **Reconfirmar `FINPROJECAOFLUXOCAIXA*` no banco (R-1)** — se ausente, solicitar dump de produção.
- **Cria:** `analysis/E11-dre-projecao.md`, `matriz-rtv.md#E11`, `matriz-rot.md#E11`, `golden/CALC-E11-*.md`.
- **Cobre:** RN-05-014.
- **Branch:** `feat/mod-05-e11-analise` · **Commit:** `docs(mod-05): análise DRE/Projeção/Seleção (E11-T01)` · **Depende de:** E10-T05

### E11-T02 · Entidades + mappings + DbSets E11 · tipo: domain
- **Cobre:** E11-T01. **Branch:** `feat/mod-05-e11-entidades` · **Commit:** `feat(mod-05): entidades/mappings/DbSets E11 (E11-T02)` · **Depende de:** E11-T01

### E11-T03 · `SelecaoDocumentoService` (sem entidade) + RTV · tipo: service
- **Objetivo:** serviço de consulta/filtro exposto por interface; consumido por E6/E12/E14.
- **Cobre:** `VAL-xx#E11` de seleção. **Branch:** `feat/mod-05-e11-selecao` · **Commit:** `feat(mod-05): SelecaoDocumentoService (E11-T03)` · **Depende de:** E11-T02

### E11-T04 · Apuração de DRE + Projeção (serviço + paridade) · tipo: parity
- **Objetivo:** `DreApuracaoService` (soma classes/operações por título) + `ProjecaoFluxoCaixaService`; golden exatos. Impressão → **record de dados** (CLR-08).
- **Cobre:** `CALC-xx#E11`; RN-05-014.
- **Branch:** `feat/mod-05-e11-apuracao` · **Commit:** `feat(mod-05): apuração de DRE e projeção + paridade (E11-T04)` · **Depende de:** E11-T03

### E11-T05 · Controllers + `contracts/dre-projecao.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e11-contrato` · **Commit:** `feat(mod-05): contrato, controllers e migration E11 (E11-T05)` · **Depende de:** E11-T04

---

## Épico E12 — Programação de Cobrança e Transação entre Filiais

### E12-T01 · Análise · tipo: analysis
- **Objetivo:** `ProgramacaoCobranca`(+Parcela) (régua), `TransacaoFilial/{TransacaoFilial, TransacaoFinanceira, FilialMovimento}` (lançamentos casados, sequencial **global**).
- **Cria:** `analysis/E12-cobranca-transacao.md`, `matriz-rtv.md#E12`, `matriz-rot.md#E12`.
- **Cobre:** RN-05-017, RN-05-018.
- **Branch:** `feat/mod-05-e12-analise` · **Commit:** `docs(mod-05): análise E12 (E12-T01)` · **Depende de:** E11-T05

### E12-T02 · Entidades + mappings + DbSets E12 · tipo: domain
- **Cobre:** E12-T01. **Branch:** `feat/mod-05-e12-entidades` · **Commit:** `feat(mod-05): entidades/mappings/DbSets E12 (E12-T02)` · **Depende de:** E12-T01

### E12-T03 · Serviço de programação (CRUD + RTV) · tipo: service
- **Cobre:** `VAL-xx#E12`. **Branch:** `feat/mod-05-e12-servico` · **Commit:** `feat(mod-05): serviço de programação de cobrança + RTV (E12-T03)` · **Depende de:** E12-T02

### E12-T04 · `ExecutarTransacaoFilialHandler` (ROT) · tipo: operation
- **Objetivo:** lançamentos casados nas 2 filiais, sequencial global; teste integração + rollback por `OP-xx#E12`.
- **Cobre:** `OP-xx#E12`; RN-05-017.
- **Branch:** `feat/mod-05-e12-handler` · **Commit:** `feat(mod-05): ExecutarTransacaoFilialHandler + ROT (E12-T04)` · **Depende de:** E12-T03

### E12-T05 · Controllers + `contracts/cobranca-transacao-filial.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e12-contrato` · **Commit:** `feat(mod-05): contrato, controllers e migration E12 (E12-T05)` · **Depende de:** E12-T04

---

## Épico E13 — Consultas

### E13-T01 · Análise das ~30 views `Consultas/*` · tipo: analysis
- **Objetivo:** para cada `Consultas/*Consulta.cs` mapear a view `vw*` real (`fin_meta.txt`), colunas, filtros, e a qual endpoint `GET` / read-model pertence. Herança (`ChequeEmitidoConsultaBase`, `DocumentoParcConsulta`).
- **Cria:** `analysis/E13-consultas.md`, `contracts/consultas.md`.
- **Cobre:** RN-05-001 (consulta de parcela), suporte aos demais épicos.
- **Branch:** `feat/mod-05-e13-analise` · **Commit:** `docs(mod-05): análise das consultas (E13-T01)` · **Depende de:** E12-T05

### E13-T02 · Read-models + query-methods + endpoints `GET` · tipo: service
- **Objetivo:** `record`s de leitura em `Domain/Consultas/`; query-methods nos repositórios de leitura (`ReadContext`, `NoTracking`, paginação materializada); controllers `GET`.
- **Cobre:** `contracts/consultas.md`.
- **Constituição:** Artigo VII.4/VII.5.
- **Branch:** `feat/mod-05-e13-readmodels` · **Commit:** `feat(mod-05): read-models e endpoints de consulta (E13-T02)` · **Depende de:** E13-T01

### E13-T03 · Testes de consulta · tipo: service
- **Objetivo:** testes de integração das consultas paginadas (filtros, total, `NoTracking`).
- **Branch:** `feat/mod-05-e13-testes` · **Commit:** `test(mod-05): consultas paginadas (E13-T03)` · **Depende de:** E13-T02

---

## Épico E14 — Integração Bancária (fase dedicada final)

### E14-T01 · Análise + decisão de libs · tipo: analysis
- **Objetivo:** `legacy-*-audit` em `View/ArquivoRemessaView` (706), `View/ArquivoRetorno{Base (421), BaseView (313), 240View (270), 400View (227), ViewOutro (250)}`, `View/{AprovacaoDoctoPagarView (411), LiberacaoDoctoPagarView (528)}`, conciliação OFX. **Decisão final** `BoletoNetCore` vs. parser próprio (`research.md §1`); tabelas `FINCNAB`/`FINCNABDETALHE`.
- **Cria:** `analysis/E14-integracao-bancaria.md`, `matriz-rtv.md#E14`, `matriz-rot.md#E14`, `research.md` (atualiza §1 com a decisão).
- **Cobre:** RN-05-016, RN-05-015.
- **Branch:** `feat/mod-05-e14-analise` · **Commit:** `docs(mod-05): análise de integração bancária + decisão de libs (E14-T01)` · **Depende de:** E13-T03

### E14-T02 · Entidades CNAB + mappings + DbSets · tipo: domain
- **Objetivo:** `Cnab`, `CnabDetalhe` (armazenamento) + mappings + DbSets.
- **Cobre:** E14-T01. **Branch:** `feat/mod-05-e14-entidades` · **Commit:** `feat(mod-05): entidades CNAB (E14-T02)` · **Depende de:** E14-T01

### E14-T03 · Geração de remessa CNAB (240/400) + boleto · tipo: operation
- **Objetivo:** `GerarRemessaHandler` (seleciona parcelas via `SelecaoDocumentoService`, gera arquivo, grava `FinCnab`, atualiza nosso-número/remessa na parcela, incrementa `ContaBancaria.UltimoNossoNumero/UltimoNumeroArquivo`); linha digitável/código de barras (string). Golden: arquivo gerado = arquivo do legado byte a byte para os mesmos dados.
- **Cobre:** `OP-xx#E14` de remessa, `CALC-xx#E14` (nosso-número, dígitos); boleto da parcela `OP-E4-26`, `VAL-E4-34, 35, 37..41` e a imagem `FINDOCUMENTOPARCELAIMAGEM`; RN-05-016.
- **Branch:** `feat/mod-05-e14-remessa` · **Commit:** `feat(mod-05): geração de remessa CNAB e boleto (E14-T03)` · **Depende de:** E14-T02

### E14-T04 · Processamento de retorno CNAB · tipo: operation
- **Objetivo:** `ProcessarRetornoHandler` (lê 240/400, por ocorrência baixa/atualiza parcela, dispara `LiquidarParcelaHandler` quando liquidação). Golden: mesmo arquivo de retorno → mesmos efeitos que o legado.
- **Cobre:** `OP-xx#E14` de retorno; RN-05-016.
- **Branch:** `feat/mod-05-e14-retorno` · **Commit:** `feat(mod-05): processamento de retorno CNAB (E14-T04)` · **Depende de:** E14-T03

### E14-T05 · Conciliação OFX · tipo: operation
- **Objetivo:** `ConciliacaoBancariaService` (lê OFX, cruza extrato × `FinMovimento`, marca conciliado).
- **Cobre:** `OP-xx#E14` de conciliação; RN-05-005.
- **Branch:** `feat/mod-05-e14-ofx` · **Commit:** `feat(mod-05): conciliação bancária OFX (E14-T05)` · **Depende de:** E14-T04

### E14-T06 · Aprovação/liberação de contas a pagar · tipo: operation
- **Objetivo:** `AprovarDoctoPagarHandler`, `LiberarDoctoPagarHandler` (lote); RN-05-015.
- **Cobre:** `OP-xx#E14` de aprovação/liberação (inclui a aprovação da parcela a pagar — `DOCUMENTOAPROVADO`, máquina de estados de `#E4-parcela`); RN-05-015.
- **Branch:** `feat/mod-05-e14-aprovacao` · **Commit:** `feat(mod-05): aprovação/liberação de contas a pagar (E14-T06)` · **Depende de:** E14-T05

### E14-T07 · Controllers + `contracts/integracao-bancaria.md` + migration · tipo: contract
- **Branch:** `feat/mod-05-e14-contrato` · **Commit:** `feat(mod-05): contrato, controllers e migration E14 (E14-T07)` · **Depende de:** E14-T06

---

## Pendências cross-módulo (FKs e infraestrutura)

> Registro permanente (decisão do usuário, 2026-12-27): toda FK, cadastro ou regra de outro módulo que o MOD-05 usa e que
> ainda não existe no sistema novo entra aqui, conferida no legado (`projeto_tag_1906/`). Atualizar a cada tarefa que ler
> uma tabela nova de outro módulo. Levantamento inicial: FKs reais das tabelas `FIN*` (`sys.foreign_keys` do banco de dev).
>
> **Regra 18 (2026-12-27):** daqui em diante, uma FK desta lista que uma tarefa nova precise vira tarefa anterior (migrar o
> cadastro, backend e tela), salvo exceção explícita do usuário anotada na linha.
>
> **Plano de recuperação (decisão do usuário, 2026-12-27):** as FKs desta lista já usadas por telas em develop (Documento,
> Lançamento manual) são migradas numa ordem que o usuário aprova, começando pelo Tipo de Documento (PX-02, origem do
> incidente), cada uma com spec e tarefa próprias; a tela que usa a FK é revista quando o cadastro dela chegar.
> Exceções registradas: PX-09 (Empresa/Filial) e PX-10 (Usuário) — vêm do login.

### Infraestrutura

| # | Pendência | Situação |
|---|---|---|
| PX-01 | **Sequencial fora da transação** — `GeradorSequencialService` gravava `GLOSEQUENCIALITEM` por outra conexão (`VersatusDbContext`), sem incremento atômico, e não criava sequencial novo (o INSERT omitia o id, que não é identity). No legado, `GeradorSequencial.SetSequencial` roda na transação do chamador. | **Corrigida** em `fix/sequencial-transacao` (2026-12-27): transação do contexto de escrita do módulo (`IParticipanteTransacao`), `NUMERO = NUMERO + 1` atômico, filtro empresa/filial e criação com `MAX + 1` / `IDTIPO` 230-232, como o legado. |

### Itens deixados para trás — revisar no momento oportuno (RV)

> Pedido do usuário (2026-12-28): tudo o que uma decisão deixa para depois fica gravado aqui, com o gatilho de revisão,
> para ser revisado no momento oportuno. Complementa as listas PX (FKs sem cadastro) e RR (rateio). Toda tarefa que
> deixar algo para trás acrescenta a linha na própria tarefa e cita no relatório; ao começar uma tarefa, conferir se
> algum gatilho desta lista chegou.

| # | Item deixado para trás | Origem (tarefa / decisão) | Revisar quando | Situação |
|---|---|---|---|---|
| RV-01 | Operação — aba **Estoque** (`GLOOPERACAOESTOQUE`; FK `ESTTIPOMOVIMENTACAO`) | E5-T09b0 (2026-12-28) | migração do MOD-03 (Material/Estoque) | pendente |
| RV-02 | Operação — abas **Venda** e **Entrada venda** (`GLOOPERACAOVENDA`, `GLOOPERACAOENTRADAVENDA`) | E5-T09b0 | migração do MOD-04 (Faturamento) | pendente |
| RV-03 | Operação — abas **Compra** e **Saída compra** (`GLOOPERACAOCOMPRA`, `GLOOPERACAOSAIDACOMPRA`) | E5-T09b0 | migração do MOD-06 (Compra) | pendente |
| RV-04 | Operação — aba **Folha** (`GLOOPERACAOFOLHA`) | E5-T09b0 | migração do MOD-09 (RH) | pendente |
| RV-05 | Operação — aba **Movimento produção** (`GLOOPERACAOMOVIMENTOPRODUCAO`; FK `TRBAPLICACAOPRODUTO`) | E5-T09b0 | migração do MOD-12 (Produção) | pendente |
| RV-06 | Operação — aba **Contrato** (`GLOOPERACAOCONTRATO`) | E5-T09b0 | migração do MOD-10 (Contratos) | pendente |
| RV-07 | Operação — aba **Transporte** (`GLOOPERACAOTRANSPORTE`) | E5-T09b0 | migração do MOD-13d (Transporte) | pendente |
| RV-08 | Operação — aba **Nota fiscal serviço** (`GLOOPERACAONOTAFISCALSERVICO`) | E5-T09b0 | migração do MOD-13e (NFS-e) | pendente |
| RV-09 | Operação — **Regra de rateio** da filial (`GLOOPERACAOFILIAL.IDGLOREGRARATEIO`), só leitura | E5-T09b0 (exceção Regra 18) | épico do rateio (logo depois da Operação) | pendente |
| RV-10 | Operação — **Modelo de impressão** nas abas de liquidação (`IMPDOCUMENTOIMPRESSAO`, PX-15), só leitura | E5-T09b0 (exceção Regra 18) | migração do módulo de impressão | pendente |
| RV-11 | Operação — **Tributo** nas abas de contas a receber / a pagar (`GLOOPERACAOTRIBUTO` → `GLOTRIBUTO`, PX-13), só leitura | E5-T09b0 (exceção Regra 18) | cadastro de Tributo (MOD-07) | pendente |
| RV-12 | Usuário (PX-10) e Empresa/Filial (PX-09) sem tela de cadastro | Regra 18 (exceção, 2026-12-27) | migração dos cadastros do MOD-02 | pendente |
| RV-13 | Parâmetros de nível **Perfil** (`AcaoPadraoDoctoFinanceiro` → usa Receber; `PermiteAlterarNaturezaMovtoCaixaBanco` → desligado) | E4-T08a, E5-T04b2 | suporte a Perfil no `ParametroRepository` (MOD-02) | pendente |
| RV-14 | **Comissão** do documento (`CalculoComissao.SetComissao`, `IComissaoGravacaoPorta` → `ComissaoGravacaoPendente`) | E4-T07a1, T07b | migração da comissão (MOD-02) | pendente |
| RV-15 | Cópia da forma de pagamento a partir da distribuição (`Assimilar(IDistFormaPagto)`) | E5-T04c1 | migração da distribuição de formas (Faturamento) | pendente |
| RV-16 | Consulta de parcelas: colunas **Dias de atraso**, **Item financeiro** e **Total na data** (`SelecaoDocumento`) | E4-T09b | épico E11 | pendente |
| RV-17 | Itens do E4 de outros módulos: `VAL-E4-43`, `CALC-E4-12`, montagens de `OP-E4-16` (frota, distribuição, CT-e, NFS-e, contrato), `AssimilarDevolucao` (`OP-E4-24`) | E4 (nota acima do E5) | migração de cada módulo dono | pendente |
| RV-18 | Transferência: histórico padrão da operação da origem (FT-B3) | E5-T09b (spec) | volta da E5-T09b, para aprovação | pendente |
| RV-19 | Tela de **Banco** (`FBanco`, PX-12) sem tarefa | levantamento das FKs (2026-12-27) | plano de recuperação das FKs | pendente |
| RV-20 | `BUICSCODE` (FINCLASSE, PX-16): dono não localizado no legado | levantamento das FKs (2026-12-27) | cadastro de Classe financeira (épico do rateio) | pendente |
| RV-21 | Segurança: chave do JWT fixa no `Program.cs` (repositório público) | E5-T06b (2026-12-27) | correção de segurança à parte (`fix/`) | pendente |
| RV-22 | Segurança: senhas expostas no histórico do repositório (`sa`, ICP/VPS) — trocar | sessões anteriores | ação do usuário | pendente |
| RV-23 | Testes `BancoReal` com falha intermitente por concorrência (uma vez, na E5-T07a) | E5-T07a | se repetir: rodar esses testes em sequência | observar |
| RV-24 | Auditoria da Regra 19 nos enums já migrados: conferir cada `enum` do SharedKernel e dos módulos usado em coluna (ex.: `ProcessoOrigem`, que não tem 0, 723 e 1490 do `GLOTIPOENUMERADO` pai 129) contra o legado e o banco, e trocar por `int` + lista do banco onde o banco tiver valores a mais | Regra 19 (2026-12-28) | Tarefa própria logo depois da E5-T09b0a; antes, cada tarefa confere os enums que tocar | pendente |
| RV-25 | `RealDatabaseSchemaTests` (AcessoGlobal) falha ao ler `Usuarios`: o banco de dev não tem a coluna `GLOUSUARIO.TemaModo` do mapeamento novo; a rodada padrão exclui esse teste | E5-T09b0a (achado) | Quando a coluna for criada no banco (script do tema) ou o mapeamento for revisto — SQL-03 ativado em `scripts/sql/aplicar-no-banco.sql` (2026-12-31); fecha quando o banco novo receber o script e o teste passar | pendente |
| RV-26 | `GLOSEQUENCIAL` 140 `Documento13` sem o tipo de documento 13 (sobra de um tipo excluído fora do sistema); o tipo 7 tem "Gerar sequencial" ligado sem a linha `Documento7` (criada no primeiro número) | E5-T09b0b (achado) | Com a base de homologação: conferir se existe lá e se pode ser apagada | pendente |
| RV-27 | Tela de valores do índice econômico (`FIndiceEconomicoValor`, rotina 37: valores diários/mensais em `GLOINDICEECONOMICOVALOR`, hoje vazia no dev) | E5-T09b0c0 (IE-D2) | antes do primeiro uso real da conversão por índice (E4/E6) | pendente |
| RV-28 | Tela do Item financeiro escolhe a Operação pela busca do financeiro, sem cadastro de Operação no sistema novo (exceção da Regra 18) | E5-T09b0c (decisão do usuário) | ao concluir a E5-T09b0d: ligar a busca ao cadastro novo | pendente |
| RV-29 | Tela de Entidade: os `Select` de FK das abas (rota de venda/entrega/cobrança, vendedor, portador, condição de pagamento, centro de custo, projeto, tabela de preço, operação, categorias…) têm ~77 opções **fixas no código** (ex.: "Rota Nordeste"), sem vir do banco — podem gravar códigos inexistentes. Também: os papéis agência, instituição financeira e comissionado no `Lookup` ainda sem cadastro | E5-T09b0c1 (achado) | tarefa E5-T09b0c2 (F1b) | resolvido: as abas saíram da tela (EL-02); as FKs voltam com RV-31..RV-37 |
| RV-30 | `Lookup` F2: lupa (pesquisa em grade com os filtros da configuração do cadastro, `LookupContainer` do legado) e o menu de várias rotinas no botão Info (`menuRotinas`) | E5-T09b0c1 (escopo) | quando uma tela precisar de pesquisa avançada ou de mais de uma rotina por FK | pendente |
| RV-31 | Papel **Cliente** (`GLOCLIENTE` + filhas): backend dos campos e tela. FKs: rota de venda/entrega/cobrança, área de venda, categoria, conceito, vendedor (comissionado), portador (PX-17), condição de pagamento, item financeiro; enumerados tipo de frete, meio de publicidade, imóvel, situação SPC (Regra 19). Inclui situação e recado da entidade no `Lookup` (F3) . **Parâmetros (RV-40):** `DisponibilizarClienteFilial` — defeito achado: hoje o cliente novo é gravado sem `GLOCLIENTEEMPRESA` e sem filial (EP-05); `ConceitoPadraoClienteNovo` e `BloquearUsuarioTrocarConceito` (nível Perfil) | E5-T09b0c2 (EL-05) | antes da primeira tela que use dados do cliente (venda, financeiro do cliente) | pendente |
| RV-32 | Papel **Fornecedor** (`GLOFORNECEDOR` + filhas): categoria, condição de pagamento, centro de custo e projeto (rateio, RR), contas e filiais | E5-T09b0c2 (EL-05) | antes da primeira tela de compra | pendente |
| RV-33 | Papel **Funcionário** (`GLOFUNCIONARIO`): CTPS, CNH, PIS, RAIS; enumerados de salário, situação, conta, raça, deficiência (Regra 19) | E5-T09b0c2 (EL-05) | módulo de folha | pendente |
| RV-34 | Papel **Transportadora** (`GLOTRANSPORTADORA` + veículos): categoria; enumerados tipo de proprietário, transportador e frete | E5-T09b0c2 (EL-05) | antes da primeira tela de nota/frete | pendente |
| RV-35 | Papel **Filial**: CNAE e código de serviço fiscal, carteira digital, classificação industrial; regime ISS, perfil SPED, indicador de atividade, emitente MDF-e | E5-T09b0c2 (EL-05) | módulo fiscal | pendente |
| RV-36 | Papel **Obra**: cliente, tabela de preço, categoria, centro de custo, projeto, operações de atendimento e devolução, situação | E5-T09b0c2 (EL-05) | módulo de obra/contrato | pendente |
| RV-37 | Papéis comuns (representante, comissionado, agência, inst. financeira, outro, prospecto, intermediador, contador, aluno, professor): categorias, usuário vinculado, agência, cliente responsável, tipo de comissão | E5-T09b0c2 (EL-05) | antes da liquidação/comissão (comissionado) e do cadastro de agência | pendente |
| RV-38 | Tela de Entidade: endereços, telefones, contatos, CNAEs e empresas vinculadas. **Trava aplicada (fix/entidade-enderecos-trava, 2026-12-28):** a tela não envia mais essas listas e o servidor não mexe nos gravados (antes salvar apagava e reincluía os endereços com a primeira cidade e o primeiro tipo de logradouro do banco); endereços só para consulta, demais subabas com aviso "em migração"; tipo de endereço com os códigos do legado (10/11/12/327, Regra 19). **Falta, para editar:** cadastros de Cidade, Bairro e Tipo de logradouro (PX-20), Tipo de contato (PX-21) e CNAE (PX-22) antes (Regra 18); id pelo gerador sequencial; CEP sem máscara (coluna de 8); coluna ENDERECOCOMPLETO não mapeada; tipo de telefone com os códigos do legado (14..17); com o cadastro rápido de bairro e cidade a partir do endereço (`FCadastroBairroCidade`, CB-D4 da spec_cadastro_cidade_bairro) | E5-T09b0c2 (achado) | RV-39 | **RV-38c feito (2026-12-30, spec_entidade_cnaes_empresas):** CNAEs da jurídica (VAL-CN-01..03, principal em IDGLOCNAEPRINCIPAL) e empresas vinculadas (vínculo da inclusão, PAR-18, VAL-EE-01..06); física tipo jurídica → RV-54. **RV-38b feito (2026-12-29, spec_entidade_telefones_contatos):** abas Telefones e Contatos editáveis — grade com Incluir/Editar/Excluir e diálogo (RT-D1); regras VAL-TE-01..02 e VAL-CO-01..06 no diálogo e no servidor; e-mail do contato validado pelo valor novo (RT-D2, divergência intencional: o legado validava o antigo); tipo de telefone 14..17 (Regra 19); obrigatórios com mensagem nova (RT-D3); ids pelos sequenciais EntidadeTelefone e EntidadeContato; PAR-03 com teste do contato. O dev não tem tipos de contato nem contatos; os 96 telefones têm o número na Observação. Falta: RV-38c CNAEs e empresas. **RV-38a2 feito (2026-12-29, spec_cadastro_bairro_cidade):** botões "+" ao lado da cidade e do bairro no diálogo do endereço abrem o cadastro rápido (FCadastroBairroCidade): valores iniciais pelo servidor (`GET api/Cidade/cadastro-rapido`, CR-D2), troca de país e aviso da UF, cidade e primeiro bairro gravados numa transação só (`POST api/Cidade/com-bairro`, CR-D1); modo Bairro grava pelo `POST api/Bairro`. **RV-38a1 feito (2026-12-29, spec_entidade_enderecos):** endereços editáveis — diálogo com Lookups de cidade, tipo de logradouro e bairro, sugestão pelo CEP (GLOENDERECO), regras VAL-EN-01..15 e OP-EN-01..12, ENDERECOCOMPLETO, id pelo sequencial, parâmetros PAR-63..65. Falta: RV-38a2 cadastro rápido de bairro e cidade (FCadastroBairroCidade), RV-38b telefones e contatos (tipo de telefone 14..17), RV-38c CNAEs e empresas |
| RV-39 | Tela de Entidade, Dados gerais e Informações gerais: campos não enviados ao servidor (sexo, estado civil, grau de instrução, regime tributário, natureza jurídica, enquadramento, contribuinte ICMS, CNAEs, empresas) com valores de enumerado fixos no código — conferir pela Regra 19 quando forem gravados. **Inclui (TE-D3, spec_cadastro_tipo_especifico):** o campo Tipo específico de entidade volta à tela (Lookup `tipoEspecificoEntidade` filtrado pelo tipo de pessoa, VAL da busca "Deve ser informado tipo específico da entidade do tipo '{0}'."), tipo padrão pelos PAR-48/49 com a mensagem de `ValidarTipoEspecificoEntidadeDefault`, "Sugerir física do tipo jurídica" (`SetEntidadeFisicaJuridicaTipoEspecifico`) e obrigatoriedade pelos PAR-52/53/54 (`ValidarConfiguracaoTipoEspecificoEntidade`), com teste por valor **RV-39a feito (2026-12-30, spec_entidade_dados_gerais v1.1):** enumerados com os códigos do legado (sexo, estado civil, regime, enquadramento, contribuinte ICMS, StatusCnpjCpf, TipoValidacaoCampo), 0 = não informado, todos os campos dos Dados gerais gravados, Nome/razão social corrigidos, e-mails na tela e conferidos (VAL-DG-07), PAR-42 e PAR-51 cobertos. **RV-39b feito (2026-12-30):** tipo específico na Entidade (IDGLOTIPOESPECIFICOENTIDADE), padrão do PAR-48/49 (OP-TE-01, VAL-TE-01), só tipos do tipo de pessoa (VAL-TE-02), marca automática da característica de jurídica (OP-TE-02) e obrigatoriedade do PAR-52/53/54 conferida no servidor (VAL-TE-03). | E5-T09b0c2 (achado) | junto com RV-38 | feito |
| RV-40 | Parâmetros da Entidade e dos cadastros do MOD-02 (26): lacunas da Regra 21 (`specs/parametros/matriz-parametros.md`, status `lacuna`): conferir cada parâmetro no legado (onde e como é lido, servidor ou tela), no banco (tipo, nível, valores — Regra 19) e no código novo; testar cada valor possível; marcar `coberto` e baixar `LacunasTeto` em `ParametrosConferidosTests`. Inclui os de nível **Perfil**, que o sistema novo ainda não lê (DÚVIDA 2026-10-21). **Conferido em `docs/spec_entidade_parametros.md` (feat/mod-02-entidade-parametros, 2026-12-28):** cobertos PAR-09, 17, 44, 50, 60; os outros 21 passaram para o RV ou PX dono (RV-31, 36, 37, 39, 44, 45 e PX-23), com a regra do legado descrita na spec | Regra 21 (auditoria 2026-12-28) | antes da próxima tarefa na tela de Entidade (RV-38) | resolvido |
| RV-41 | Parâmetros de caixa/banco e domínio (8): lacunas da Regra 21 (`specs/parametros/matriz-parametros.md`, status `lacuna`): conferir cada parâmetro no legado (onde e como é lido, servidor ou tela), no banco (tipo, nível, valores — Regra 19) e no código novo; testar cada valor possível; marcar `coberto` e baixar `LacunasTeto` em `ParametrosConferidosTests` | Regra 21 (auditoria 2026-12-28) | antes do E6 (liquidação) | pendente |
| RV-42 | Parâmetros do documento e da parcela (19): lacunas da Regra 21 (`specs/parametros/matriz-parametros.md`, status `lacuna`): conferir cada parâmetro no legado (onde e como é lido, servidor ou tela), no banco (tipo, nível, valores — Regra 19) e no código novo; testar cada valor possível; marcar `coberto` e baixar `LacunasTeto` em `ParametrosConferidosTests` | Regra 21 (auditoria 2026-12-28) | antes do E6 (liquidação) | pendente |
| RV-43 | Parâmetros do movimento, formas, saldo e item financeiro (7): lacunas da Regra 21 (`specs/parametros/matriz-parametros.md`, status `lacuna`): conferir cada parâmetro no legado (onde e como é lido, servidor ou tela), no banco (tipo, nível, valores — Regra 19) e no código novo; testar cada valor possível; marcar `coberto` e baixar `LacunasTeto` em `ParametrosConferidosTests` | Regra 21 (auditoria 2026-12-28) | antes da E5-T09b (transferência) | pendente |
| RV-44 | Parâmetros de medidas e volume do Estoque (7: `ReceberMedida1..3`, `ReceberVolume`, `TipoDimensaoMedida1..3`), lidos pelo `GlobalUtil` do legado: conferir e testar cada valor (Regra 21) | RV-40 (spec_entidade_parametros) | quando o MOD-03 (Estoque) migrar as medidas | pendente |
| RV-45 | Parâmetro `IntegracaoPlugin` (integração com o e-commerce, `Entidade.cs:2592`): conferir e testar (Regra 21) | RV-40 (spec_entidade_parametros) | quando a integração com o e-commerce for migrada | pendente |
| RV-46 | Coluna `ALIQUOTAREDUCAOCOMPRAGOVERNO` (GLOPAIS, GLOESTADO, GLOCIDADE) existe no banco mas não na classe do legado do snapshot: não mapeada | PX-20a (spec_cadastro_dinamico) | quando o MOD-07 (tributo) migrar a redução de alíquota de compra governamental |
| RV-47 | Telas `FPais` e `FEstado` não estão no snapshot `projeto_tag_1906`: montadas com o cadastro em grade a partir do FormGrade das classes (CD-D1). Conferir com a tela real se aparecer outra fonte do legado | PX-20a (spec_cadastro_dinamico) | quando aparecer outra cópia do cliente do legado |
| RV-48 | Snapshot das migrations do AcessoGlobal (`AcessoGlobalDbContextModelSnapshot`) parado desde 2026-06-11: não tem Histórico padrão, Índice econômico, Tipo de documento e ainda tem o `IdEstado` inventado, e não há teste de modelo pendente como no GestaoFinanceira. O banco é schema-first (nada foi criado por migration); uma baseline vazia agora puxaria toda essa diferença | PX-20a (spec_cadastro_dinamico) | antes da primeira migration de verdade do AcessoGlobal: gerar a baseline e o teste de modelo, como `MigrationBaselineE5Tests` |
| RV-49 | `estado` no catálogo do `Lookup`: a chave é a UF (texto) e o `Lookup` só aceita id numérico — extensão genérica para chave texto | PX-20a (spec_cadastro_dinamico) | PX-20b (Cidade), a primeira tela com FK de Estado | resolvido (PX-20b): o `Lookup` aceita chave número ou texto (`ChaveLookup`), e `estado` entrou no catálogo |
| RV-50 | Natureza jurídica: o banco de dev é de uma versão do legado mais nova que o snapshot (tela FNaturezaJuridica, rotina 16, tipos 2046/2047, coluna IDTIPOENTEGOVERNAMENTAL). Classificação e Ente governamental foram feitos pelo que o banco mostra (NJ-D1: ente só e sempre com o tipo 2046) | PX-24 (spec_cadastro_natureza_grau) | quando o código da versão nova do legado aparecer: conferir a tela FNaturezaJuridica e as regras do ente | aberto |
| RV-51 | Grau de instrução (`RHGRAUINSTRUCAO`, Gestão RH) ficou no AcessoGlobal porque o MOD-09 ainda não tem projeto (GI-D1) | PX-25 (spec_cadastro_natureza_grau) | início do MOD-09 (Gestão RH): mover entidade, serviço, controller e tela para o módulo | aberto |
| RV-52 | Front responsivo, Fase 2: CrudModal e diálogos em tela cheia abaixo de `sm`; CrudTable e CadastroDinamico com rolagem horizontal; todas as `Tabs` internas roláveis; barras de botões com quebra de linha; trava de fonte | spec_front_responsivo (2026-12-29) | logo depois da Fase 1 (`feat/front-responsivo-shell`) | feito (2026-12-30, `feat/front-responsivo-componentes`) |
| RV-53 | Front responsivo, Fase 3: telas densas (FDocumento, FEntidade, FMovimentoCaixaBanco, consultas) e usos de celular escolhidos, uma tarefa por tela com spec própria | spec_front_responsivo (2026-12-29) | quando o usuário escolher os usos de celular, ou ao refazer cada tela | aberto |
| RV-55 | GLOENTIDADE.OBRA aceita NULL no banco, mas o papel Obra (IsObra) é mapeado como bool obrigatório; nenhuma linha do dev tem NULL. Ler NULL daria erro | RV-39a (trava EntidadeDadosGeraisBancoRealTests) | papel Obra (etapa 2 da Entidade): mapear com a nulidade do banco | aberto |
| RV-56 | Inscrição rural: no legado fica no painel do papel Cliente, não nos Dados gerais (DG-D4); a tela nova a mostrava nos Dados gerais sem coluna no banco e foi tirada de lá | RV-39a (spec_entidade_dados_gerais) | papel Cliente (etapa 2 da Entidade) | resolvido na Cliente parte 1 (campo no cabeçalho do papel) |
| RV-54 | CNAE da entidade física com característica de jurídica: o legado mostra a aba CNAE também para ela, mas GLOENTIDADEJURIDICACNAE só aceita entidade com registro jurídico (FK). O sistema novo mostra a aba só para pessoa jurídica (ED-D5) | RV-38c (spec_entidade_cnaes_empresas) | quando houver o legado em execução ou a base de homologação: conferir o que a tela faz nesse caso | aberto |
| RV-57 | Tipo de frete do Cliente (GLOCLIENTE.IDTIPOFRETE, grupo 18): a coluna existe no banco, mas não na tela do snapshot; foi mapeada e mostrada (CL-D5). CONTACONTABIL da GLOCLIENTE não foi mapeada (sem campo na tela) | Cliente parte 1 (spec_entidade_cliente_parte1) | quando houver a versão nova do legado: conferir o campo e a CONTACONTABIL | aberto |
| RV-58 | Troca do comissionado do Cliente com senha de aprovação (UsaTrocarComissionado, CL-D8): o campo fica só leitura e o servidor não o altera | Cliente parte 1 (spec_entidade_cliente_parte1) | papel Comissionado (PX-32) | aberto |
| RV-59 | PAR-04 `BloquearUsuarioTrocarConceito` e PAR-10 `ConceitoPadraoClienteNovo` são de nível Perfil: o comportamento está testado para cada valor, mas até o RV-13 o servidor os lê sem valor (trava desligada, sem conceito padrão) | Cliente parte 1 | RV-13 (leitura do nível Perfil) | aberto |
| RV-60 | Hora de cobrança do Cliente (GLOCLIENTE.HORACOBRANCA, datetime): a tela nova grava a hora com a data 01/01/1900 (data base do SQL); nenhum cliente do dev tem hora gravada para conferir a data que o legado usa | Cliente parte 1 (cliente.ts) | quando houver o legado em execução ou a base de homologação | aberto |
| RV-61 | Tirar o papel Cliente exclui as cinco listas (OP-CL2-03), mas não os lançamentos SPC (`GLOCLIENTESPC`, FK para `GLOCLIENTE`): com SPC gravado, a exclusão falha no banco. O dev não tem SPC | Cliente parte 2 (spec_entidade_cliente_parte2, CL2-D1) | Cliente parte 4 — SPC | resolvido 2026-12-31: tirar o papel (e excluir a entidade ou o cliente) com SPC é recusado com mensagem, sem apagar o histórico (CL4-D5) |
| RV-62 | Lookup da filial na aba Filial do Cliente: lista as filiais ativas de **todas** as empresas, como a `vwFilial` (CL3-D3). O dev só tem uma filial e uma empresa; conferir se o legado filtra pela empresa logada | Cliente parte 3 (spec_entidade_cliente_parte3, CL3-D3) | Base de homologação ou banco com mais de uma empresa | aberto |
| RV-63 | Mensagem de quem não tem acesso à filial (VAL-CF-03): o texto do legado está no arquivo de idiomas (`FEntidade`, item 4), que não temos; a tela e o servidor usam uma mensagem nova com o usuário e a filial (CL3-D2) | Cliente parte 3 (spec_entidade_cliente_parte3, CL3-D2) | Quando o arquivo de idiomas do legado aparecer | aberto |
| RV-64 | Hora de inclusão do lançamento SPC (GLOCLIENTESPC.HORAINCLUSAO, datetime): grava data e hora de agora (CL4-D6); a tabela está vazia no dev, sem como conferir a data que o legado (`AmbienteServidorGlobal.HoraSistema`) grava | Cliente parte 4 (spec_entidade_cliente_parte4, CL4-D6) | primeira base com lançamentos SPC gravados pelo legado | aberto |
| RV-65 | Entidade `Banco` do sistema novo (`Domain/Finance/Banco.cs` + `BancoMapping`): as colunas existem, mas com nomes trocados — `Nome` gravava na `DESCRICAO` e `Codigo` na `CODIGOBANCOCOBRANCA` (código do banco de cobrança); tamanho da `DESCRICAO` era 100 (o banco tem 200) | levantamento do papel Fornecedor (2026-12-31; texto corrigido em 2027-01-01) | tarefa do papel Fornecedor (sub-aba Contas, FK `IDGLOBANCO`) | **resolvido** em `feat/mod-02-fornecedor-parte1`: propriedades `Descricao` e `CodigoBancoCobranca`, tamanho 200, mapeamento conferido com o banco (FN-D5) |
| RV-66 | Filiais do fornecedor (`GLOFORNECEDORFILIAL`: conta contábil e plano contábil por filial) — não estão na tela da Entidade do legado; são mantidas por `FEntidadeFilialBase` e `FManutencaoFornecedorContaContabil` e dependem do plano contábil (PX-14). Vazia no dev | papel Fornecedor parte 1 (FN-D7, 2027-01-01) | migração do plano contábil (PX-14) ou da tela de manutenção da conta contábil do fornecedor | aberto |
| RV-67 | Tirar o papel Fornecedor (ou excluir a Entidade) de um fornecedor usado em outros módulos (documentos, compras): no legado dá erro de FK do banco, sem mensagem; hoje o sistema novo também falha na gravação, sem trava própria | papel Fornecedor parte 1 (FN-D7, 2027-01-01) | migração do primeiro módulo que grava fornecedor (compras ou documentos a pagar) — criar a trava com mensagem, como a do SPC (CL4-D5) | aberto |
| RV-68 | Tirar o papel Intermediador comercial (ou excluir a Entidade) de um intermediador usado em documentos de venda (`VENDOCUMENTO`, `VENTIPODOCUMENTO`): no legado dá erro de FK do banco, sem mensagem; hoje o sistema novo também falha na gravação, sem trava própria. Vazio no dev | papéis Intermediador e Agência (IA-D6, 2027-01-02) | migração do módulo de Venda — criar a trava com mensagem própria, como a do representante (RP-D3) | pendente |

### Telas e regras a refazer quando o rateio chegar (RR)

> Pedido do usuário (2026-12-27): toda tela ou regra que no legado tem rateio e que foi feita com o rateio como porta
> pendente entra aqui, para ser refeita quando o épico do rateio (depois do cadastro de Operação, E5-T09b0) for implementado.
> Atualizar a cada tarefa nova que encontrar rateio no legado.

| # | Tela / regra | Tarefa que fez | O que falta | Situação |
|---|---|---|---|---|
| RR-01 | `FDocumento` — aba **Rateio** do documento | E4-T09a1..a3 | aba Rateio (centro de custo, classe, projeto) e a regravação na manutenção (hoje `alterarRateio = false`) | **refazer** |
| RR-02 | `FMovimentoCaixaBanco` — aba **Rateio** do lançamento manual | E5-T09a | aba Rateio; a tela envia `rateioInformado = false` | **refazer** |
| RR-03 | `FTransferenciaContas` — aba **Rateio** e `ReaplicarPercentuaisRateio` ao executar | E5-T09b (spec) | aba Rateio; a spec prevê `rateioInformado = false` | **fazer com o rateio** |
| RR-04 | `FMovimentoRateio` — tela do rateio financeiro | — (fora da E5-T09) | a tela inteira | **fazer** |
| RR-05 | Documento: `IRateioDocumentoPorta` → `RateioDocumentoPendente` | E4-T05b, T07a1..c | gravar, excluir, cancelar (movimento invertido) e manter o rateio do documento | **refazer** |
| RR-06 | Tributo com classe: `IRateioTributoPorta` → `RateioTributoPendente` | E4-T05b | rateio dos tributos por classe | **refazer** |
| RR-07 | Movimento: `IRateioMovimentoPorta` → `RateioMovimentoPendente`, `VAL-E5-20`, `MsgRateioGravado` / `MsgRateioExclusao` | E5-T04b1, T06b | gravar e excluir o rateio do movimento e da transferência | **refazer** |
| RR-08 | Saldo do rateio (`SaldoRateioHelper`): `CALC-E5-19..22`, `OP-E5-36, 37`, `DÚVIDA-E5-6` | adiado (DÚVIDA-E5-8) | motor do saldo e o recálculo | **fazer** |
| RR-09 | Contrapartida do rateio na liquidação (`CALC-E5-23`) | E5-T05b (só o cálculo) | ligar na liquidação (E6) | **fazer no E6** |
| RR-10 | Item financeiro — aba Disponibilidade, coluna Classe (parâmetro UsaClasse): escolhida pela busca de classes analíticas, sem cadastro de Classe | E5-T09b0c (decisão do usuário) | ligar ao cadastro de Classe financeira do épico do rateio | **refazer com o rateio** |

Regra: a partir de agora, toda tela nova cujo legado tenha rateio entra nesta lista na própria tarefa, com o que ficou de fora.

### Cadastros referenciados por FK, sem tela no sistema novo

| # | Tabela (FK de) | Tela do legado | Módulo dono | Uso no MOD-05 | Situação |
|---|---|---|---|---|---|
| PX-02 | `GLOTIPODOCUMENTO` (FINDOCUMENTO) | `aplicativo.acesso.global/FTipoDocumento` | MOD-02 | flag sequencial (número do documento), padrões do tipo | **resolvida** (E5-T09b0b, 2026-12-28) |
| PX-03 | `GLOOPERACAO`, `GLOOPERACAOFILIAL` (FINDOCUMENTO, FINMOVIMENTO, FINITEMFINANCEIRO, FINITEMFINANCEIROOPERACAO, …) | `aplicativo.acesso.global/FOperacao` | MOD-02 | tipo, natureza, histórico padrão, regra de rateio, movimento de entidade | **sem tela** |
| PX-04 | `GLOFORMAPAGAMENTO` (FINDOMINIOPERIODOFORMAPAGTO, FINFORMAPAGTOCONDICAOPAGTO, FINLIQUIDACAOESTORNOFORMAPAGTO) | `aplicativo.acesso.global/FFormaPagamento` | MOD-02 | formas do período e da liquidação (E2, E5, E6) | **sem tela** |
| PX-05 | `GLOHISTORICOPADRAO` (FINITEMFINANCEIROOPERACAO) | `aplicativo.acesso.global/FHistoricoPadrao` | MOD-02 | histórico padrão do documento e do movimento | **resolvida** (E5-T09b0a, 2026-12-28) |
| PX-06 | `GLOINDICEECONOMICO` (FINDOCUMENTO, FINDOCUMENTOPARCELA, FINITEMFINANCEIRO, …) | `aplicativo.acesso.global/FIndiceEconomico` | MOD-02 | conversão por índice (E3, E4) | **resolvida** (E5-T09b0c0, 2026-12-28) |
| PX-07 | `GLOBANDEIRACARTAO` (FINDOCUMENTOCARTAO, FINLIQUIDACAOESTORNOFORMAPAGTO) | `aplicativo.acesso.global/FBandeiraCartao` | MOD-02 | taxa por bandeira, movimento de cartão | **sem tela** |
| PX-08 | `GLOCENTROCUSTO`, `GLOPROJETO` (FINRATEIO, FINMOVIMENTORATEIO, FINSALDORATEIO, FINADTOACERTODISTRIBUICAO) | `aplicativo.acesso.global/FCentroCusto`, `FProjeto` | MOD-02 | rateio (porta pendente D2) | **sem tela** |
| PX-09 | `GLOEMPRESA`, `GLOFILIAL` (17 tabelas) | `aplicativo.acesso.global/FEmpresa`, `FFilial` | MOD-02 | escopo de tudo | **sem tela** |
| PX-10 | `GLOUSUARIO` (34 tabelas) | `aplicativo.acesso.global/FUsuario` | MOD-02 | auditoria, vínculo caixa/usuário, domínio | **sem tela** |
| PX-11 | `GLOMEIOCONTATO` (FINCOBRADOR) | `aplicativo.acesso.global/FAgendaMeioContato` | MOD-02 | meio de contato do cobrador | **sem tela** |
| PX-12 | `GLOBANCO` (FINCHEQUERECEBIDO, FINDOCUMENTOPARCELA, GLOFORNECEDORCONTA) | `aplicativo.gestao.financeira/FBanco` | MOD-05 (tela) / tabela `GLO` | banco da parcela, do cheque e da conta do fornecedor | **sem tela** — exceção aprovada pelo usuário em 2026-12-31: a sub-aba Contas do Fornecedor usa a busca `GET /api/Banco/lookup` (Lookup `banco`, sem Info); a tela de Banco entra numa tarefa própria, com a cobrança |
| PX-13 | `GLOTRIBUTO` (FINDOCUMENTOTRIBUTO) | `aplicativo.gestao.tributo/FTributo` | MOD-07 | tributos do documento (E4) | **sem tela** |
| PX-14 | `CONPLANOCONTABIL` (FINCAIXABANCO, FINCLASSE) | `Aplicativo.Gestao.Contabil/FPlanoContabil` | MOD-13b | conta contábil do caixa e da classe | **sem tela** |
| PX-15 | `IMPDOCUMENTOIMPRESSAO` (FINCONTABANCARIA) | `aplicativo.impressao/FDocumentoImpressao` | impressão | modelo de impressão da conta | **sem tela** |
| PX-16 | `BUICSCODE` (FINCLASSE) | não localizada no legado | ? | classe financeira | **conferir** o dono |
| PX-17 | `GLOPORTADOR` (FINDOCUMENTOPARCELA, GLOCLIENTEEMPRESA…) | cadastro dinâmico do legado (rotina 39, `IPortador`) | MOD-02 | portador da parcela | ✅ feito — cadastro em grade (spec_cadastros_cliente_grade v1.0, 2026-12-30); rota /acesso-global/iportador, por filial; Lookup `portador` com botão Info |
| PX-18 | `GLOFORMACOBRANCA` (GLOCONDICAOPAGAMENTO, FINDOCUMENTOPARCELA) | cadastro dinâmico do legado (rotina 100, `IFormaCobranca`) | MOD-02 | forma de cobrança da condição e da parcela | **sem tela** (Lookup sem botão Info) |
| PX-19 | `GLOGRUPOCONDICAOPAGAMENTO` (GLOCONDICAOPAGAMENTO) | cadastro dinâmico do legado (rotina 358, `IGrupoCondicaoPagamento`) | MOD-02 | grupo da condição de pagamento | **sem tela** (Lookup sem botão Info) |
| PX-20 | `GLOCIDADE`, `GLOBAIRRO`, `GLOTIPOLOGRADOURO` (GLOENTIDADEENDERECO) | `FCidade`, `FBairro` (tipo de logradouro: conferir a tela no legado) | MOD-02 | cidade, bairro e tipo de logradouro do endereço da entidade (RV-38) | **Plano (decisão do usuário 2026-12-28, Entidade totalmente funcional):** PX-20a = componente de cadastro em grade + País, Estado e Tipo de logradouro (`feat/mod-02-cadastro-dinamico`, spec_cadastro_dinamico, Regra 22); PX-20b = Cidade e Bairro no cadastro em grade, com as extensões E1..E4 e a chave texto do Lookup (`feat/mod-02-cidade-bairro`, spec_cadastro_cidade_bairro v1.0; feito 2026-12-28); depois PX-21, PX-22 e PX-23 (feitos 2026-12-29); RV-38/39 dividido (decisão do usuário 2026-12-29): PX-24+PX-25 (Natureza jurídica e Grau de instrução) → RV-38a1 endereços (spec_entidade_enderecos, EN-D1: dividido em 2026-12-29) → RV-38a2 cadastro rápido de cidade e bairro (FCadastroBairroCidade, CB-D4) → RV-38b telefones e contatos → RV-38c CNAEs e empresas → RV-39 Dados gerais (etapa 1); etapa 2 = papéis Cliente → Fornecedor → comuns → Transportadora, com as FKs antes; Funcionário/Filial/Obra com folha/fiscal/obra.
| PX-21 | `GLOTIPOCONTATO` (GLOENTIDADECONTATO) | sem tela própria: rotina 80, cadastro em grade (`ITipoContato`) | MOD-02 | tipo do contato da entidade (RV-38) | **Feito (2026-12-29):** cadastro em grade `/acesso-global/itipocontato`, `api/TipoContato`, `tipoContato` no catálogo do Lookup (`feat/mod-02-tipo-contato`, spec_cadastro_tipo_contato v1.0) |
| PX-22 | `GLOCNAE` (GLOENTIDADEJURIDICACNAE) | `FCnae` | MOD-02 | CNAE da entidade jurídica (RV-38) | **Feito (2026-12-29):** cadastro em grade `/acesso-global/cnae`, `api/Cnae`, `cnae` no catálogo do Lookup ("{Classificação} - {Descrição}", CN-D1) (`feat/mod-02-cnae`, spec_cadastro_cnae v1.0) |
| PX-23 | `GLOTIPOESPECIFICOENTIDADE` (GLOENTIDADE.IDGLOTIPOESPECIFICOENTIDADE, opcional) | conferir a tela no legado | MOD-02 | tipo específico da entidade; campo tirado da tela até existir o cadastro (EP-07). Parâmetros PAR-48, 49, 52, 53, 54 (Regra 21) | **Feito (2026-12-29):** cadastro em grade `/acesso-global/tipoespecificoentidade` com as extensões genéricas E5 (enumerado) e E6 (visível por condição), `api/TipoEspecificoEntidade` (lookup com filtro `fisicaJuridica`), `tipoEspecificoEntidade` no catálogo do Lookup (`feat/mod-02-tipo-especifico`, spec_cadastro_tipo_especifico v1.0). O campo na Entidade e os PAR-48, 49, 52, 53, 54 foram para o RV-39 (TE-D3) |
| PX-24 | `GLONATUREZAJURIDICA` (GLOENTIDADE.IDGLONATUREZAJURIDICA) | cadastro em grade (`NaturezaJuridica.cs`, FormGrade) | MOD-02 | natureza jurídica da entidade (RV-39). Registrada em 2026-12-29 (Regra 18) | **Feito (2026-12-29):** cadastro em grade `/acesso-global/naturezajuridica` (spec_cadastro_natureza_grau) com a extensão genérica E7 (listas do GLOTIPOENUMERADO 920 e 2041, Regra 19); Classificação e Ente governamental tirados do banco (NJ-D1, revisão no RV-50) |
| PX-25 | `RHGRAUINSTRUCAO` (GLOENTIDADEFISICA.IDRHGRAUINSTRUCAO) | cadastro em grade (`Gestao.RH/GrauInstrucao.cs`, FormGrade) | Gestão RH | grau de instrução da entidade física (RV-39). Registrada em 2026-12-29 (Regra 18) | **Feito (2026-12-29):** cadastro em grade `/acesso-global/igrauinstrucao` com a extensão genérica E8 (campo inteiro); fica no AcessoGlobal até o MOD-09 existir (GI-D1, RV-51) |
| PX-26 | `GLOCLIENTECONCEITO` (GLOCLIENTE.IDGLOCLIENTECONCEITO) | `FClienteConceito` (classe com FormGrade) | MOD-02 | conceito do cliente (papel Cliente, etapa 2). Registrada em 2026-12-30 (Regra 18) | **Plano do papel Cliente (decisão do usuário 2026-12-30, Regra 18):** 1) cadastros em grade de Conceito do cliente, Tipo de bem, Meio de publicidade, Área de venda, Rota e Portador (PX-17); 2) Categoria (PX-31); 3) Cliente parte 1 (Informação, Financeiro, Pessoal, Profissional, Bem e imóvel, Complemento); 4) parte 2 (Referência, Sócio, Parente, SPC — o SPC saiu, CL2-D1); 5) parte 3 (Filial e Empresa), com Projeto (PX-08), Plano contábil (PX-14) e Comissionado como exceção registrada (busca só leitura, sem botão Info) — passo 1 ✅ feito (Conceito com a extensão E9; rota /acesso-global/clienteconceito); passo 2 ✅ Categoria (PX-31); passo 3 ✅ Cliente parte 1 (PR #122); passo 4 ✅ Cliente parte 2 — Cartões, Referência, Bem, Parente e Sócio (spec_entidade_cliente_parte2); passo 5 ✅ Cliente parte 3 — aba Filial (spec_entidade_cliente_parte3; o plano contábil não está na tela do legado, sem exceção PX-14); passo 6 ✅ Cliente parte 4 — Cliente SPC (rotina 162, spec_entidade_cliente_parte4; RV-61 resolvido); papel Cliente completo; passo 7 ✅ papel Representante (spec_entidade_representante, antes do Fornecedor pela Regra 18 — decisão do usuário 2026-12-31: Banco fica como exceção PX-12 na sub-aba Contas); passo 8 ✅ papel Fornecedor parte 1 (spec_entidade_fornecedor_parte1: campos, Representantes, Contas com o banco pela busca sem Info — PX-12 — e Complemento; RV-65 resolvido; filiais do fornecedor → RV-66); próximo: papéis comuns em 5 tarefas (decisão do usuário 2027-01-01): (1) ✅ Prospecto, Outro e Contador (`docs/spec_entidade_prospecto_outro_contador.md`); (2) ✅ Intermediador comercial e Agência (`docs/spec_entidade_intermediador_agencia.md`); (3) Tipo de comissão ✅ (`docs/spec_ftipocomissao.md`) → Comissionado (usuário vinculado = exceção PX-10); (4) Instituição financeira (carteira digital PayE = exceção); (5) Transportadora com placas; Aluno e Professor ficam para o módulo Educacional |
| PX-27 | `GLOTIPOBEM` (GLOCLIENTEBEM.IDGLOTIPOBEM) | cadastro em grade (`TipoBem.cs`, FormGrade) | MOD-02 | tipo do bem do cliente (aba Bem e imóvel). Registrada em 2026-12-30 (Regra 18) | ✅ feito — cadastro em grade (spec_cadastros_cliente_grade v1.0, 2026-12-30); rota /acesso-global/itipobem |
| PX-28 | `GLOMEIOPUBLICIDADE` (GLOCLIENTEEMPRESA.IDGLOMEIOPUBLICIDADE) | cadastro em grade (`MeioPublicidade.cs`, FormGrade) | MOD-02 | meio de publicidade do cliente na empresa. Registrada em 2026-12-30 (Regra 18) | ✅ feito — cadastro em grade (spec_cadastros_cliente_grade v1.0, 2026-12-30); rota /acesso-global/imeiopublicidade |
| PX-29 | `GLOAREAVENDA` (GLOCLIENTEFILIAL.IDGLOAREAVENDA) | cadastro em grade (`AreaVenda.cs`, FormGrade) | MOD-02 | área de venda do cliente na filial. Registrada em 2026-12-30 (Regra 18) | ✅ feito — cadastro em grade (spec_cadastros_cliente_grade v1.0, 2026-12-30); rota /acesso-global/iareavenda |
| PX-30 | `GLOROTA` (GLOCLIENTEFILIAL.IDGLOROTAENTREGA, IDGLOROTAVENDA, IDGLOROTACOBRANCA) | cadastro em grade (`Rota.cs`, FormGrade) | MOD-02 | rotas de entrega, venda e cobrança do cliente na filial. Registrada em 2026-12-30 (Regra 18) | ✅ feito — cadastro em grade (spec_cadastros_cliente_grade v1.0, 2026-12-30); rota /acesso-global/irota |
| PX-31 | `GLOCATEGORIA` (GLOCLIENTE.IDGLOCATEGORIA; pai, analítico/sintético) | `FCategoria` | MOD-02 | categoria do cliente; backend já existe, falta a tela. Registrada em 2026-12-30 (Regra 18) | ✅ feito — cadastro em grade (spec_cadastro_categoria v1.0, 2026-12-30); rota /acesso-global/categoria; Lookup `categoria` com botão Info; a regra "categoria do cliente analítica" (ValidarTipoConta) fica para o Cliente parte 1 |
| PX-32 | `GLOCOMISSIONADO` (GLOAREAVENDA.IDGLOCOMISSIONADO; PK id + filial) | papel Comissionado da Entidade (`Comissionado.cs`) | MOD-02 | comissionado da Área de venda e, depois, da aba Filial do Cliente. Registrada em 2026-12-30 (spec_cadastros_cliente_grade CG-D2) | exceção registrada: Lookup `comissionado` só busca, sem botão Info, até o papel Comissionado (etapa 2, comuns); o servidor confere o código na filial |

Já migradas: `GLOENTIDADE` (`FEntidade` — os papéis Cliente, Portador, Agência, Comissionado e Instituição financeira estão na
tela nova; conferir cada papel quando o épico que o usa for implementado), `GLOCONDICAOPAGAMENTO` e `GLOFORMACOBRANCA`
(`FCondicaoPagamento`), parâmetros (`FParametro`). `GLOTIPOENUMERADO` é enumerado do sistema, sem cadastro.

---

## Fecho do módulo

### Z-T01 · Migration consolidada + DI final + registro de rotas · tipo: migration
- **Objetivo:** revisar todas as migrations, `AddGestaoFinanceira()` completo, rotas React registradas em `App.tsx` + menu.
- **Pronto quando:** `dotnet build`/`dotnet test` e `npm run build`/`npm test` **100% verdes** (Lei 13).
- **Branch:** `feat/mod-05-fecho` · **Commit:** `feat(mod-05): fecho do módulo — migrations, DI e rotas` · **Depende de:** E14-T07

### Z-T02 · `/analyze MOD-05` — gate de cobertura (consolidação) · tipo: analysis
- **Objetivo:** rodar `sdd-analyze` no **modo completo** — V1–V7 no módulo inteiro; veredito verde obrigatório (todas as `VAL-xx`/`OP-xx`/`CALC-xx` cobertas). Cada épico já passou pelo gate incremental (`/analyze MOD-05 --epico E?` na sua tarefa `analysis`); aqui a checagem é de **cross-épico**: regra que só aparece na junção de dois épicos, propriedade compartilhada, contradição spec↔tasks acumulada.
- **Cria/atualiza:** `analyze-report.md` (consolida as rodadas incrementais).
- **Branch:** `docs/mod-05-analyze` · **Commit:** `docs(mod-05): relatório de análise de cobertura` · **Depende de:** Z-T01

### Z-T03 · `/handoff` — Log de Progresso · tipo: —
- Atualiza `specs/04-CONTRATO-DA-IA.md` §5 e `specs/00-INDICE-GERAL.md`.

---

## Resumo de cobertura (verificação `sdd-tasks §5`)

- **RN-05-001..020:** todas referenciadas em ≥1 tarefa (E1, E3–E14).
- **VAL-xx / OP-xx / CALC-xx:** criados nas tarefas `analysis` de cada épico (E?-T01) e
  consumidos pelas tarefas `service`/`operation`/`parity`/`frontend` do mesmo épico. O
  **gate incremental** (`/analyze MOD-05 --epico E?`, na própria `analysis`) valida a
  ligação 1:1 dentro do épico antes de o código do épico ir para `develop`; o
  `sdd-analyze` completo (Z-T02) consolida e cobre o cross-épico.
- **Épicos do `plan.md §3`:** E0, E1, E3, E2, E4, E5, E6, E7, E8, E9, E10, E11, E12, E13,
  E14 — todos com tarefas. Ordem de execução conforme dependências declaradas.
- **Frontend (CLR-07):** E3, E4, E6, E9 (escopo núcleo) — demais sem tarefa `frontend`.
- **Pré-requisito externo:** MOD-02 rateio antes de E5-T02 (marcado na abertura do E5).
