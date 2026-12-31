# Spec — Papel Representante da Entidade

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-31 (RP-D1..RP-D4 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papel Representante (etapa 2 da Entidade), antes do papel Fornecedor ·
> **Data:** 2026-12-31
> **Legado:** `servidor/objeto de negócio/acesso.global/Representante.cs` (289 l: construtor l. 31–34,
> `OnBeforeExecutarPersistir` l. 58–74, `IdCategoria` l. 99–113); `cliente/.../aplicativo.acesso.global/FEntidade.cs`
> (aba `TabPageRepresentante` l. 12235–12243 e l. 12495–12540, `binderControlRepresentante_BeforeAction` l. 15702–15706,
> `AtivarTabRepresentante` l. 18564–18571).

## 1. Objetivo

O papel Fornecedor tem a sub-aba **Representantes** (`GLOFORNECEDORREPRESENTANTE`), com FK para `GLOREPRESENTANTE`.
Pela **Regra 18**, o cadastro do representante vem antes. No legado, o representante não tem tela própria: é um papel
da Entidade, marcado no quadro de papéis, com a aba **Representante** na tela da Entidade. Esta tarefa faz esse papel
funcionar por completo. Decisão do usuário em 2026-12-31: "Representante antes, Banco como exceção".

Hoje, no sistema novo, marcar o papel Representante só grava o indicador `GLOENTIDADE.REPRESENTANTE`. A linha da
`GLOREPRESENTANTE` não é criada, e a aba mostra o aviso "em migração". No legado, marcar o papel e gravar sempre cria
essa linha (o binder da aba persiste o objeto `Representante` com o id da entidade).

**Regra 18:** as FKs do representante são a categoria (`GLOCATEGORIA`, cadastro pronto) e o usuário de inclusão e
alteração (`GLOUSUARIO`, vem do login, exceção PX-10). Nenhum cadastro novo antes.
**Regra 19:** não há enumerado.
**Regra 20:** a categoria usa o `Lookup` tipo `categoria`, que já existe, com botão Info.
**Regra 21:** `Representante.cs` não lê nenhum parâmetro. O teto de lacunas não muda (44).
**Regra 22:** não é cadastro: é um papel dentro da tela da Entidade, como o Cliente.

## 2. Banco (banco de dev)

`GLOREPRESENTANTE`: 0 linhas; nenhuma entidade com `REPRESENTANTE = 1`; sem linha na `GLOSEQUENCIAL` (não precisa:
o id é o da entidade).

| Coluna | Tipo | Nulo | Observação |
|---|---|---|---|
| IDGLOREPRESENTANTE | int | não | PK, FK para `GLOENTIDADE` (o id da entidade) |
| IDGLOCATEGORIA | int | sim | FK `GLOCATEGORIA` |
| ATIVO | smallint | não | padrão 1 (construtor l. 33) |
| IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO | int, datetime, datetime | sim | na inclusão |
| IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO | int, datetime, datetime | sim | na alteração |

Tabela que aponta para ela: só `GLOFORNECEDORREPRESENTANTE` (vazia no dev). Não precisa de SQL novo.

## 3. Regras do legado

- **VAL-RP-01 (categoria analítica):** o setter `IdCategoria` chama `SetInfoTipoEntidade.ValidarCategoria`, a mesma
  regra do cliente (CL-11): categoria que não existe → recusa; categoria sintética → "Categoria deve ser do tipo
  'analítico'.".
- **OP-RP-01 (inclusão):** marcar o papel e gravar cria a linha com o id da entidade, Ativo = 1, a categoria informada
  e o usuário, a data e a hora de inclusão (`OnBeforeExecutarPersistir`, l. 60–65).
- **OP-RP-02 (alteração):** gravar de novo atualiza categoria e Ativo, e o usuário, a data e a hora de alteração
  (l. 66–71).
- **OP-RP-03 (desmarcar o papel):** exclui a linha da `GLOREPRESENTANTE`. Se o representante estiver ligado a algum
  fornecedor (`GLOFORNECEDORREPRESENTANTE`), o legado falha com erro de FK do banco, sem mensagem.
- **UI-RP-01:** a aba tem Categoria, Ativo e o quadro "Usuário" (inclusão e alteração, só leitura). O quadro some
  enquanto o representante está sendo incluído (`AtivarTabRepresentante`, l. 18570–18571).

## 4. Decisões para aprovação

- **RP-D1: aba Representante na tela da Entidade, como no legado.** Categoria (`Lookup` categoria), Ativo e o quadro
  de inclusão/alteração, só leitura, escondido enquanto o papel ainda não foi gravado. Substitui o aviso
  "em migração".
- **RP-D2: os dados viajam junto com a Entidade**, como no Cliente: `SalvarEntidadeDto.Representante`
  (`IdCategoria`, `Ativo`). Marcou o papel → cria ou atualiza; desmarcou → exclui. Se o bloco não vier, o servidor só
  cria a linha com os padrões (Ativo, sem categoria) quando o papel é marcado, e não mexe numa linha já gravada.
- **RP-D3: tirar o papel de um representante ligado a fornecedor é recusado com mensagem nova:** "O representante
  está vinculado a fornecedores e não pode ser excluído." No legado era erro de FK do banco. Mesmo padrão do SPC
  (CL4-D5); a trava vale ao desmarcar o papel e ao excluir a Entidade.
- **RP-D4: endpoint de leitura `GET /api/Representante/{id}`** com os dados da aba e os nomes dos usuários de
  inclusão e alteração, e `GET /api/Representante/lookup?texto=` (representantes com o nome da entidade; código exato
  acha também inativo, como o cliente). O lookup é o que a sub-aba Representantes do Fornecedor vai usar. Entra também
  o tipo `representante` no catálogo de lookups, com botão Info para a Entidade.

## 5. Tela

Aba **Representante** (quando o papel está marcado), no lugar do aviso "em migração":
- Categoria — `<Lookup tipo="categoria">`, opcional.
- Ativo — caixa de marcação, padrão marcada.
- Quadro "Usuário": usuário, data e hora de inclusão e de alteração, só leitura; só com o papel gravado.

## 6. Servidor

- Entidade `Representante` (POCO) + `RepresentanteMapping` (Fluent API, `GloRepresentante`, colunas da seção 2,
  bool → smallint pela conversão global) + `DbSet<Representante> Representantes`.
- `EntidadeRepresentanteService`: `SincronizarAsync(id, marcado, dto)` (OP-RP-01..03, VAL-RP-01, RP-D3),
  `ObterAsync(id)`, `LookupAsync(texto)`, `MotivoNaoExcluirAsync(id)`.
- `EntidadeService.ProcessarPapeisAsync` chama o serviço novo depois do Cliente; a exclusão da Entidade confere o
  motivo (como o SPC).
- `RepresentanteController` (`api/Representante`): `GET {id:int}`, `GET lookup`.

## 6a. Notas da implementação

- A leitura da aba ficou em `GET /api/Entidade/{id}/representante`, como a do Cliente (`/api/Entidade/{id}/cliente`); o
  `RepresentanteController` tem só o `GET lookup`.
- A `GLOFORNECEDORREPRESENTANTE` foi mapeada já nesta tarefa (entidade `FornecedorRepresentante`, só leitura), porque
  a trava RP-D3 precisa dela. A sub-aba Representantes do Fornecedor vem na tarefa do papel Fornecedor.
- Saíram do front os campos inventados do representante (`idCategoriaRepresentante`, `rAtivo` e a lista
  `represClientes`, que não existe no legado nem no banco).
- RV-65 (novo): a entidade `Banco` do sistema novo usa colunas que não existem no `GLOBANCO`; será corrigida na tarefa do
  Fornecedor, que usa o banco na sub-aba Contas.

## 7. Testes

- Unidade (SQLite): inclusão com padrões e com categoria; alteração com auditoria; categoria inexistente e sintética;
  desmarcar exclui; desmarcar com vínculo a fornecedor recusa; bloco ausente não mexe na linha gravada; lookup
  (nome, código exato inativo); leitura com nomes dos usuários.
- Banco de dev (com rollback): colunas da `GLOREPRESENTANTE`; marcar o papel numa entidade real cria a linha;
  desmarcar exclui.
- Front (Vitest): conversão do bloco para o servidor, visibilidade do quadro de usuário, guarda de fonte de que a aba
  usa o `Lookup` categoria e não tem mais o aviso "em migração".
