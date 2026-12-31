# SQLs aplicados no banco — registro único

> **Para que serve:** este é o lugar único que diz o que o sistema novo mudou no banco do legado. Ao trocar o banco
> (outro banco de dev, homologação ou produção), rode o script consolidado
> [`scripts/sql/aplicar-no-banco.sql`](../scripts/sql/aplicar-no-banco.sql) e confira a seção 3.
>
> **Regra:** toda vez que um SQL for aplicado em qualquer banco (DDL, carga de dado ou correção), ele entra **aqui** e
> no script consolidado, no mesmo commit, com data, motivo e se precisa ir para um banco novo. Sem isso o SQL não
> deve ser rodado.

## 1. Situação do banco atual (conferida em 2026-12-31, só leitura)

- O EF Core **nunca** aplicou migration no banco: a `__EFMigrationsHistory` existe e está vazia. As migrations do
  Gestão Financeira (`BaselineE2..E5`) são baselines vazias, e as do Acesso Global (`InitialCreate`,
  `AddLookupRepositories`) nunca foram rodadas. **Não rode `dotnet ef database update` no banco do legado.**
- O que existe no banco e não veio do legado é só o que está na seção 2 (SQL-01 e SQL-02).
- Os sequenciais (`GLOSEQUENCIAL`) que o sistema novo usa são criados sozinhos no primeiro uso, como no legado. Não
  precisam de script.

## 2. Scripts

| ID | Data | O que faz | Por quê | Banco atual | Banco novo |
| :--- | :--- | :--- | :--- | :--- | :--- |
| SQL-01 | 2026-07-25 | Cria `GLOMODULO.PrefixoRota`, `CorHex`, `IconeMui` e `GLOROTINA.RotaWeb`; preenche os 29 módulos e a rota web das rotinas 23, 24 e 25 | Menu do sistema novo (cores, ícones e rotas). Sem as colunas, o menu e a busca do menu dão erro | aplicado | **obrigatório** |
| SQL-02 | 2026-07-25 | Cria a tabela `GloFavorito` e o índice `IX_GloFavorito_Usuario` | Favoritos do menu. Sem a tabela, o menu dá erro | aplicado | **obrigatório** |
| SQL-03 | 2026-12-31 | Cria `GLOUSUARIO.TemaModo` | Tema claro/escuro do usuário, que já está no mapeamento novo (RV-25). Liberado pelo usuário em 2026-12-31 | **não aplicado** (o banco atual será trocado) | **obrigatório** |
| SQL-00 | 2026-09-04 | `UPDATE GLOENTIDADE SET IDFISICAJURIDICA = 2 WHERE IDFISICAJURIDICA = 1` | Correção de dado: 2 entidades gravadas pelo sistema novo com o código errado (DEC-007) | aplicado | **não aplicar** (é correção daquele banco); só conferir com a consulta da seção 3 |

Origem dos textos: SQL-01 e SQL-02 em `specs/prompts-execucao/update_glo_modulo_favorito.sql`; SQL-03 em
`specs/prompts-execucao/update_glo_usuario_tema_modo.sql`; SQL-00 em `specs/decisoes/dec-007-fix-entidadetipopessoa.sql`.

## 3. Depois de trocar o banco

1. Backup do banco novo e rodar `scripts/sql/aplicar-no-banco.sql`.
2. Conferir que não há código de pessoa errado: `SELECT IDFISICAJURIDICA, COUNT(*) FROM GLOENTIDADE GROUP BY IDFISICAJURIDICA`
   — só devem aparecer 2 e 3.
3. Rodar os testes contra o banco real (`RealDatabaseSchemaTests`, `*BancoRealTests`). Eles conferem colunas,
   tipos e os códigos dos enumerados (`GLOTIPOENUMERADO`) contra o que o sistema novo espera. Se o banco novo for de
   uma versão mais nova do legado, é aqui que aparecem colunas ou códigos diferentes.
4. Conferir os parâmetros (`GLOPARAMETRO`) que o sistema novo lê (`specs/parametros/`): um parâmetro que não existe
   no banco faz a tela usar o valor padrão.

## 4. Histórico

- **2026-12-31:** documento criado, com o levantamento do banco atual (SQL-00..03).
- **2026-12-31:** SQL-03 (`TemaModo`) liberado pelo usuário e ativado no script consolidado.
