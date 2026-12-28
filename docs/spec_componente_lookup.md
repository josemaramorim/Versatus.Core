# Spec — Componente `Lookup` (campo de FK) · F1

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28 (LK-D1: Alterar; LK-D2: F1b da Entidade logo depois)
> **Tarefa:** F1 do componente de FK (proposta aprovada em 2026-12-28), antes da E5-T09b0c (Item financeiro).
> **Regra:** Regra 20 (`specs/03-REGRAS-ANTI-ALUCINACAO.md`) — todo campo de FK usa este componente.
> **Branch:** `feat/front-componente-lookup`

## 1. Origem no legado

`cliente.componente/Lookup.cs` (`LookupEdit`, 925 l), `LookupHelper.cs` (2.146 l), `LookupContainer.cs` (2.223 l) e as
versões próprias em `customlookup/` (entidade, estoque, garagem…). O que cada parte faz:

| Legado | O que faz | Nesta F1 |
| :--- | :--- | :--- |
| Campo código + descrição (`comboEdit`) | digitar o código ou parte da descrição resolve o registro | **sim** (já existe no `LookupField`) |
| Botão Info / F5 (`ButtonInfoClick` → `ExecutarRotina`, LookupHelper:1495-1530, 1843-1861) | abre a tela de cadastro da FK: com valor → `LoadObject`; sem valor → `JustLoadForm`; ao voltar com OK, o id carregado vira o valor (`EditValue = fl.Value`) | **sim** |
| Botão Info só com acesso (`SetButtonInfo`, :1431-1488) | o botão só aparece se o usuário tem acesso à rotina | **sim** (pelo menu do usuário) |
| Menu de rotinas (`menuRotinas`, :1462-1484) | mais de uma tela para a mesma FK → menu | não (nenhum caso nas telas atuais; volta se aparecer) |
| Lupa (`LookupContainer`) | pesquisa em grade com filtros do dicionário de dados | **F2** |
| Recado da entidade (`GetRecadoEntidade`, :1611-1668) e colunas próprias da entidade | mostra o recado ao escolher a entidade | **F3** (RV-29) |

## 2. O componente

`src/Versatus.Frontend/src/components/common/Lookup/`

- **`Lookup.tsx`** — `<Lookup tipo="tipoDocumento" label value onChange required disabled error helperText busca? />`
  - Campo igual ao `LookupField` de hoje (que é movido para cá e vira a base): floating label, busca no servidor
    com atraso, resolve a descrição do valor carregado.
  - `busca` (opcional) troca o endpoint de busca do catálogo, para as telas que filtram (ex.: tipos de documento da
    ação do documento, operações do tipo da conta). O cadastro aberto pelo botão Info continua o do catálogo.
  - **Botão ⓘ** no fim do campo e **F5** com o foco no campo: abrem o cadastro da FK num diálogo por cima da tela.
    Aparece só quando o tipo tem cadastro no catálogo **e** a rota do cadastro está no menu do usuário.
    Desabilitado quando o campo está `disabled` só para ver: aí o diálogo abre só para leitura (`view`), como o
    `ReadOnly` do legado, que não devolve valor.
- **`CadastroDialogo.tsx`** — abre o formulário do cadastro com a configuração dele:
  - com valor → carrega `GET {endpoint}/{id}` e abre em **Alterar**; sem valor → abre em **Novo** (`getDefaultValues`).
  - **Gravar** usa o `mapFormToBackend` e o `POST`/`PUT` da configuração, como a tela de cadastro; com sucesso o
    diálogo fecha e o id gravado (resposta da API, `getRecordId`) vira o valor do campo (`onChange`). Erro da API
    aparece no diálogo, sem fechar.
  - **Cancelar** fecha sem mudar o campo.
  - O formulário roda fora da aba (escopo de aba nulo), para não marcar a tela de baixo como alterada.
- **`catalogo.ts`** — uma linha por tipo de FK:

  | Campo | Exemplo |
  | :--- | :--- |
  | `busca` | `/api/TipoDocumento/lookup` |
  | `cadastro` (opcional) | `{ config: TipoDocumentoCadastroConfig, Form: TipoDocumentoForm, rota: '/acesso-global/tipodocumento' }` |
  | `pendencia` (quando não há cadastro) | `'PX-03'` |

A gravação do diálogo e a da tela de cadastro passam a usar a mesma função (tirada do `useCrudListState`), para não
duplicar a regra.

## 3. Catálogo inicial (FKs das telas que já existem)

| Tipo | Usado em | Cadastro no sistema novo | Botão Info |
| :--- | :--- | :--- | :--- |
| tipoDocumento | Documento | Tipo de documento | sim |
| indiceEconomico | Documento | Índice econômico | sim |
| historicoPadrao | (Operação, depois) | Histórico padrão | sim |
| condicaoPagamento | Documento | Condição de pagamento | sim |
| caixaBanco | Lançamento manual | Caixa/banco | sim |
| entidade | Documento, Lançamento, Consulta de parcelas | Entidade | sim (extras na F3) |
| operacao | Documento, Lançamento | — | não · PX-03 |
| portador | Documento | — | não · PX-17 |
| itemFinanceiro | Documento | — (tela na E5-T09b0c) | não, até a T09b0c |
| tributo | Documento | — | não · PX-13 |
| comissionado | Documento | — (papel da entidade) | não · RV-29 |
| bandeira | Documento | — | não · PX-07 |
| usuario | Caixa/banco, Lançamento | — | não · PX-10 |
| contaCorrente | Caixa/banco | Caixa/banco (é um `FINCAIXABANCO`) | sim |
| agencia, instituicaoFinanceira | Caixa/banco, Documento (cartão) | — (papel da entidade) | não · RV-29 |
| planoContabil | Caixa/banco | — | não · PX-14 |
| formaPagamento | Condição de pagamento | — | não · PX-04 |
| formaCobranca, grupoCondicao | Condição de pagamento | — (cadastro dinâmico no legado) | não · PX-18, PX-19 |

Cada FK sem cadastro já tem (ou ganha nesta tarefa) a linha na lista PX do `tasks.md`.

## 4. Troca nas telas que já existem

Todo campo de FK das telas abaixo passa para `<Lookup tipo=...>`, sem mudar o que é gravado:

- **Documento** (`DocumentoEdicaoForm`, `DocumentoAcoes`) — operação, entidade, tipo, índice, condição, portador,
  tributo, item financeiro, comissionado, bandeira (os 19 `LookupField`).
- **Lançamento manual** (`MovimentoEdicaoForm`) — caixa/banco, operação, entidade, usuário.
- **Consulta de parcelas** — entidade.
- **Caixa/banco** — usuários, agência, conta vinculada, instituição financeira, plano contábil.
- **Condição de pagamento** — grupo, forma de cobrança, forma de pagamento e forma da 1ª parcela (hoje `Select`).

Fica fora: **Entidade** (ver §6). Os `Select` de enumerado (tipo de conta, tipo de condição, sexo…) não são FK e ficam
como estão (Regra 19).

## 5. Testes

> Na implementação: o front não tem ambiente de DOM nos testes (sem jsdom/testing-library), então as regras do
> componente ficaram em funções puras testadas (`logica.ts`, `catalogo.ts`, `persistirCadastro.ts`); o clique no ⓘ,
> o F5 e o diálogo são conferidos na tela.

- Vitest do componente: resolve a descrição do valor; busca pelo texto; botão Info escondido sem cadastro ou sem
  acesso no menu; F5 abre o diálogo; Novo grava e devolve o id ao campo; Cancelar não muda o valor; erro da API fica
  no diálogo; campo só para ver abre o diálogo em leitura.
- Vitest do catálogo: todo tipo usado nas telas existe no catálogo; todo tipo sem cadastro tem `pendencia`.
- `npm test` e `npm run build` verdes; as suítes das telas trocadas continuam verdes.
- Na tela: Documento → ⓘ do Tipo → Novo → gravar → o tipo novo aparece selecionado (feito no banco de dev; o registro
  de teste é excluído depois pela própria tela).

## 6. Achado e pendências

- **RV-29 (novo): a tela de Entidade tem listas de FK inventadas.** Os `Select` das abas da Entidade (rota de venda,
  vendedor, portador, condição de pagamento, centro de custo, tabela de preço, operação…) mostram opções fixas no
  código (ex.: "Rota Nordeste", "Rota Sul"), cerca de 77 itens que não vêm do banco. Gravar por eles grava códigos que
  podem não existir. Proposta: tarefa própria (**F1b**) para a Entidade, com busca no servidor para cada FK e o
  `Lookup`; até lá registro como RV, sem mexer.
- **RV-30 (novo):** F2 (lupa com grade e filtros da configuração) e o menu de várias rotinas.
- **F3** (situação e recado da entidade) fica no RV-29/F1b.

## 7. Dúvidas para o usuário

- **LK-D1:** alterar o registro pelo botão Info. Com valor escolhido, proponho abrir em **Alterar** (como o legado,
  que carregava o objeto e deixava gravar). A alternativa é abrir só para ver, com um botão Novo.
- **LK-D2:** a Entidade (RV-29) como tarefa F1b logo depois desta, antes do Item financeiro, ou depois do épico do E5.
