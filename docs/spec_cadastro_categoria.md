# Spec — Cadastro de Categoria (PX-31)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (CT-D1..CT-D4 como propostas)
> **Módulo:** MOD-02 (Acesso Global) · **Pendência:** PX-31 · **Branch:** `feat/mod-02-categoria`
> **Base:** `docs/spec_cadastro_dinamico.md` (cadastro em grade) · **Plano:** PX-26 do `tasks.md` (passo 2 do papel Cliente)

## 1. Por que

O papel Cliente grava a categoria (`GLOCLIENTE.IDGLOCATEGORIA`). A mesma tabela é usada por Fornecedor, Transportadora,
Comissionado, Representante, Instituição financeira, Prospecto, Obra e outros. Pela Regra 18, o cadastro vem antes.

## 2. Legado e banco

- **Classe:** `acesso.global/Categoria.cs` — `[TableName("GloCategoria"), AutoSequencial("IdCategoria"), FormGrade("Categoria")]`.
- **Tela:** `FCategoria` (FBaseCadastro, 43 linhas), rotina 9 → `/acesso-global/categoria`. A tela só acrescenta uma
  regra: **o Tipo fica travado fora da inclusão** (`binderControl_BinderEnableChanging`).
- **Tabela `GLOCATEGORIA`:** `IDGLOCATEGORIA` int; `IDGLOCATEGORIAPAI` int NULL (a própria tabela); `DESCRICAO`
  varchar(**20**) NOT NULL; `ATIVO` smallint; `IDANALITICOSINTETICO` int NOT NULL; auditoria. **0 linhas no dev.**
- **Tipo (Regra 19):** enumerado `SinteticoAnalitico` = GLOTIPOENUMERADO pai 32: 33 Sintética, 34 Analítica — o enum e
  o banco batem. Um registro novo nasce **Analítica** e **Ativo** (construtor).
- **Sistema novo hoje:** a entidade e o mapping existem (sem serviço, controller nem tela), mas o mapping diz 100
  caracteres para a descrição, e o banco tem 20. Corrijo para 20, e a propriedade `Nome` passa a se chamar `Descricao`,
  como no legado.

**Regras do legado (transcritas):**

| Regra | Origem | Texto |
|---|---|---|
| VAL-CT-01 Descrição obrigatória | FormGrade(0, "Descrição", true) | `O campo Descrição é obrigatório` |
| VAL-CT-02 Pai diferente da própria categoria (só em alteração) | ValidarIdPai | `O IdCategoria pai '{pai}' informado deve diferente do IdCategoria ({id}).` (texto do legado, com o erro de digitação) |
| VAL-CT-03 Pai não pode ser analítica | ValidarSinteticoAnaliticoUsado (ContaPaiAnalitica) | `A conta informada é analítica e não pode ser usada como conta pai.` |
| VAL-CT-04 Categoria sintética que já agrupa outras não troca o pai (só em alteração) | ValidarSinteticoAnaliticoUsado (ContaSinteticaJaUtilizada) — ver CT-D3 | `Esta conta já é utilizada como conta pai em outras contas e não pode ter os valores Conta Pai e Extenso alterados.` |
| VAL-CT-05 Sintética → analítica só se não agrupa nenhuma | Validate → ValidarAlteracaoSinteticoAnalitico, item 2 | `Categoria não pode ser alterado de 'sintético' para 'analítico', pois já foi utilizado como agrupador neste cadastro.` |
| VAL-CT-06 Analítica → sintética só se não foi usada | Validate → ValidarTipoAnalitico, item 3 (GLOCLIENTE, GLOFORNECEDOR, GLOCOMISSIONADO, GLOTRANSPORTADORA, GLOINSTITUICAOFINANCEIRA) | `Categoria não pode ser alterado de 'analítico' para 'sintético', pois já foi utilizado no sistema.` |
| OP-CT-01 Auditoria | OnBeforeExecutarPersistir | usuário, data e hora de inclusão e alteração |
| OP-CD-01 Exclusão em uso | FK do banco (filhas e os cadastros que usam) | `CadastroRegras.MsgEmUso` |

As regras de pai (VAL-CT-02..04) rodam só quando o pai muda, como no setter do legado.

**Regra 21:** a classe e a tela não leem parâmetro; entram no manifesto.

## 3. Regra 22 — conferência com o cadastro em grade

| Item do legado | Cadastro em grade |
|---|---|
| Descrição (20), obrigatória | campo principal, sem extensão |
| Ativo | sim |
| Categoria pai (Lookup da própria tabela, opcional) | **E1** `Lookup` tipo `categoria`, com a descrição do pai na lista |
| Tipo Sintética/Analítica | **E5 + E7** enumerado com a lista do banco (pai 32) |
| Tipo travado fora da inclusão (FCategoria) | `somenteInclusao`, que já existe |
| Regras VAL-CT-02..06 | no servidor (a tela mostra a mensagem que ele devolve) |

**Proposta:** a Categoria vai para o cadastro em grade, **sem extensão nova**, mesmo com a tela própria FCategoria no
legado, porque a tela só trava o Tipo. **Peço a sua aprovação.**

## 4. Backend e Lookup

- `CategoriaService` + `api/Categoria` (paginado, `{id}`, lookup, POST, PUT, DELETE), no padrão dos outros cadastros.
- Sequencial `Categoria`, geral (`AutoSequencial("IdCategoria")`).
- Lista com Id, Descrição, Categoria pai (descrição), Tipo e Ativo.
- Catálogo do Lookup: `categoria`, com o botão Info. O Lookup do pai mostra todas as categorias ativas, como no legado; o
  servidor recusa a analítica (VAL-CT-03).
- A regra "a categoria do Cliente deve ser analítica" (ValidarTipoConta) fica para o passo 3 (Cliente parte 1), onde ela
  é usada.

## 5. Decisões para aprovação

- **CT-D1 — Regra 22:** Categoria no cadastro em grade, sem extensão nova (§3).
- **CT-D2 — Tipo depois da inclusão:** a tela trava o Tipo, como o FCategoria. O servidor aplica as regras do Validate
  do legado (VAL-CT-05 e 06) se a troca chegar por outro caminho, com as mensagens do legado.
- **CT-D3 — defeito do legado na VAL-CT-04:** ao trocar o pai de uma sintética já gravada, o legado confere se o **novo
  pai** tem filhas, e não se a **própria categoria** tem. Na prática, recusa quase toda troca de pai de uma sintética
  (todo pai sintético costuma ter filhas), e deixa passar a troca de uma sintética que agrupa outras quando o novo pai
  não tem filhas. Proponho conferir a própria categoria, que é o que a mensagem diz, e registrar como divergência
  intencional. A alternativa é reproduzir o legado.
- **CT-D4 — mapping:** descrição com 20 caracteres, como no banco, e a propriedade `Nome` renomeada para `Descricao`.

## 6. Pronto quando

1. A tela abre pelo menu (rotina 9), lista, inclui, altera e exclui; o Tipo só é editado na inclusão.
2. Testes de unidade de VAL-CT-01..06 e OP-CT-01; BancoReal com rollback (colunas, chave, inclusão, árvore e exclusão em
   uso) e o enumerado conferido com o GLOTIPOENUMERADO.
3. `dotnet build`, `dotnet test`, `npm run build` e `npm test` verdes.
