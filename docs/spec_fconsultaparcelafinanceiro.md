# Spec Funcional: Pesquisa parcela doc. financeiro (FConsultaParcelaFinanceiro)

> **Tipo:** Spec Funcional — tarefa `E4-T09b` (MOD-05)
> **Módulo:** Gestão Financeira (`Versatus.GestaoFinanceira`)
> **Versão:** 1.0 — **aprovada pelo usuário em 2026-12-25** (DÚVIDA-FC1..FC4 resolvidas com as propostas, §8)
> **Padrão de Tela:** **Padrão C — Operação / Assistente** (`FConsultaParcelaFinanceiro : FBaseProcesso`), só
> consulta: filtros → grade de resultado → *Detalhar*. Nada é gravado.
> **Legado (tela):** `cliente/cliente.aplicativo/aplicativo.gestao.financeira/FConsultaParcelaFinanceiro.cs` (233 l) +
> `.Designer.cs` (541 l) — rotina **413** "Pesquisa parcela doc. financeiro" (GLOROTINA, `RotaWeb` NULL)
> **Legado (filtros):** `User control/SelecaoDocumento.cs` (`AdicionarFiltros`, 132-165)
> **Legado (colunas):** `servidor/objeto de negócio/gestao.financeira/SelecaoDocumento.cs` (E11)
> **Contrato backend:** [`contracts/documento.md`](../specs/modulos/MOD-05/contracts/documento.md) — `GET /parcela/paginado`

---

## 1. Resumo e Objetivo

Pesquisa das parcelas de documentos financeiros por ação (a pagar, a receber, movimento de cartão), situação,
entidade, vencimento e emissão. O resultado é uma grade de parcelas; *Detalhar* abre o documento da parcela
selecionada só para leitura (no legado, `FinanceiroUtil.ExecutarConsultaDoctoFinanceiro` → `FDocumentoConsulta`).

## 2. Mapeamento de Entidades e Banco de Dados

Só leitura: `FINDOCUMENTOPARCELA` ⨝ `FINDOCUMENTO` (já mapeados no E4), mais as descrições de `GLOENTIDADE.NOME` e
`GLOTIPODOCUMENTO.SIGLADOCUMENTO` (MOD-02, leitura pela porta `ILookupFinanceiroConsulta`, como na DÚVIDA-FD1).

## 3. Requisitos Arquiteturais & Boas Práticas

- Rota `/financeiro/consultaparcelafinanceiro` (rotina 413, `RotaWeb` NULL → prefixo do módulo + objeto sem o `F`,
  como `MenuService.FormatRota` faz para a 29 e a 44).
- Página própria em `src/pages/Financeiro/FConsultaParcelaFinanceiro/` (não é cadastro: sem Novo/Excluir).
- Enums pelo valor inteiro (`useEnumOptions`): ação = pai 171, situação = pai 82 (os mesmos da `FDocumento`).
- Paginação no servidor (`page`, `limit`), materializada antes de paginar (SQL Server 2008).
- Campos `variant="outlined"`, rótulo flutuante.

## 4. Endpoints REST usados

| Rota | Uso |
|---|---|
| `GET /api/financeiro/parcela/paginado` | a pesquisa (filtros de §5.1) — **precisa de ajuste no backend, DÚVIDA-FC1** |
| `GET /api/financeiro/documento/{id}/completo` | *Detalhar* |
| `GET /api/parametro/AcaoPadraoDoctoFinanceiro` | não usado: parâmetro de nível Perfil, ainda sem suporte (ação padrão = Receber, como na E4-T08a) |

## 5. Interface Gráfica Frontend (React + MUI)

### 5.1 Filtros (painel `panelFiltro` + `SelecaoDocumento`)

| # | Campo (legado) | Filtro na API | Regra |
|---|---|---|---|
| 1 | Ação (`comboBoxAcao`) | `pagarReceber` | obrigatório; padrão **Receber** (UI-P01) |
| 2 | Situação (`comboBoxSituacao`, com "Todos") | `idSituacao` | "Todos" = sem filtro |
| 3 | Entidade (`lookupEntidade`) | `idEntidade` | cliente, fornecedor ou instituição financeira conforme a ação (UI-P02) |
| 4 | Vencimento de / até (`dateEditVencInicial/Final`) | `vencimentoDe` / `vencimentoAte` | inclusivos |
| 5 | Emissão de / até (`dateEditInicial/Final`, `PropriedadeDataFiltro = "DataEmissao"`) | `emissaoDe` / `emissaoAte` | inclusivos |
| 6 | Número do documento (busca rápida "Número do documento") | `numeroDocumento` | ver DÚVIDA-FC2 |

- A filial é sempre a do usuário logado (`EditFilial` falso nesta tela).
- Ordem do resultado: vencimento (`AddOrderBy(true, "DataVencimento")`), depois documento e parcela.

### 5.2 Grade de resultado (`gridViewFiltroParcela`)

| Coluna (legado) | Campo do legado | Origem no sistema novo |
|---|---|---|
| Filial | `IdFilialOrigem` | `idFilial` |
| Id – parc (documento) | `InfoParcela` = `"{IdDocumento} - {NumeroParcela} ({NumeroDocumento})"` | montado na tela com os campos da API |
| Tipo | `SiglaTipoDocumento` | **novo na API** (DÚVIDA-FC1) |
| Situação | `DescricaoSituacaoParcela` | `idSituacao` + rótulo do enum |
| Vencimento | `DataVencimento` | `dataVencimento` |
| Atr. | `DiasAtraso` | **pendência E11** (decisão do usuário) — coluna não exibida |
| Valor | `ValorParcela` (convertido pelo índice) | `valor` — sem conversão (DÚVIDA-FC3) |
| Pendente | `Valor` (pendente convertido) | **novo na API**: `valorPendente` (CALC-E4-13 no servidor) — sem conversão (DÚVIDA-FC3) |
| Item fin. | `TotalItemFinanceiro` | **pendência E11** — não exibida |
| Total | `Total` | **pendência E11** — não exibida |
| Entidade | `EntidadeNome` | **novo na API** (DÚVIDA-FC1) |
| Complemento | `Complemento` | **novo na API** (DÚVIDA-FC1) |

### 5.3 Ações

| Botão (legado) | Comportamento |
|---|---|
| Pesquisar (`selecaoDocumento_Executar`) | busca com os filtros; sem resultado → *"Nenhum registro encontrado para este filtro."* (UI-P03) |
| Detal**h**ar (`buttonVersatusDetalhar`) | com uma parcela selecionada, abre o documento só para leitura num diálogo (`DocumentoConsulta` da E4-T09a1) — DÚVIDA-FC4 |
| Cancelar (`buttonCancelar`) | limpa filtros e grade e volta a ação padrão (`LimparControles`) |

**UI-P04** (`LigarControles`): depois de uma pesquisa com resultado, o painel de filtros fica travado e *Detalhar*
liberado; *Cancelar* destrava. Na web, proposta: filtros sempre editáveis e *Detalhar* habilitado só com uma linha
selecionada (a pesquisa nova substitui a grade) — ver DÚVIDA-FC2.

## 6. Regras de Negócio e Matriz RTV

A tela não grava; não há VAL-xx de persistência. Regras de tela:

| ID | Regra (legado) | Mensagem | Teste |
|---|---|---|---|
| UI-P01 | ação padrão pelo `AcaoPadraoDoctoFinanceiro`; sem valor → Receber | — | config |
| UI-P02 | entidade conforme a ação (`AtualizarLookupEntidade`) | — | config |
| UI-P03 | pesquisa sem resultado | *"Nenhum registro encontrado para este filtro."* | config |
| UI-P05 | "Id – parc (documento)" | — | config (formato exato) |
| CALC-E4-13 | pendente da parcela | — | backend (já coberto na T06) + teste do DTO |

## 7. Critérios de Aceite

- **CP1:** filtros de §5.1 viram os parâmetros do `GET /parcela/paginado`; padrão Receber.
- **CP2:** grade com as colunas de §5.2 (sem Atr./Item fin./Total), paginada.
- **CP3:** sem resultado, a mensagem do legado.
- **CP4:** *Detalhar* abre o documento da parcela só para leitura.
- **CP5:** `npm run build`, `npm test`, `dotnet build` e `dotnet test` verdes.

## 8. Pendências e Dúvidas

- **DÚVIDA-FC1 — API da pesquisa (RESOLVIDA 2026-12-25: proposta aprovada):** o `tasks.md` diz que a API "já devolve" tipo, entidade e complemento, mas o
  `DocumentoParcelaListaDto` não tem esses campos nem o pendente, e o `FiltroParcelaDto` não filtra por ação, emissão
  nem número do documento. **Proposta:** acrescentar nesta tarefa, no backend, os filtros `pagarReceber`,
  `emissaoDe/Ate`, `numeroDocumento` e, no DTO da lista, `siglaTipoDocumento`, `nomeEntidade` (lidos só para os ids da
  página, como na DÚVIDA-FD1), `complemento` e `valorPendente` (CALC-E4-13, calculado no servidor). Com teste.
- **DÚVIDA-FC2 — busca rápida e cobrança (RESOLVIDA 2026-12-25: proposta aprovada):** o `SelecaoDocumento` do legado tem ainda a busca rápida por Id, número +
  parcela + tipo, nosso número, código de barras e autorização do cartão, e o filtro de forma de cobrança. É o mesmo
  componente das telas de liquidação (E11). **Proposta:** nesta tarefa só o número do documento; o resto fica para o
  E11, junto com o componente.
- **DÚVIDA-FC3 — valores convertidos (RESOLVIDA 2026-12-25: proposta aprovada):** no legado, Valor e Pendente saem convertidos do índice econômico para o índice
  de conversão do documento na data do sistema (`IndiceConversor`, E11). **Proposta:** mostrar os valores sem
  conversão (iguais quando os dois índices são o mesmo, o caso do padrão `INDICEECONOMICOPADRAO`) e registrar como
  pendência do E11.
- **DÚVIDA-FC4 — Detalhar (RESOLVIDA 2026-12-25: proposta aprovada):** **Proposta:** diálogo com a `DocumentoConsulta` (só leitura), sem abrir outra aba; o
  legado abre a `FDocumentoConsulta` (rotina 326), que no sistema novo é a própria consulta do documento.
- **Ação padrão:** Receber até existir o nível Perfil de parâmetro (mesma pendência da E4-T08a).
- **Atr., Item fin., Total:** pendência do E11 (decisão do usuário).
