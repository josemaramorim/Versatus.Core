# Spec — Entidade: CNAEs da jurídica e empresas vinculadas (RV-38c)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (ED-D1..ED-D6 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** RV-38c (`specs/modulos/MOD-05/tasks.md`)
> **Legado:** `servidor/objeto de negócio/acesso.global/EntidadeJuridicaCnae.cs`, `EntidadeJuridicaCnaeLista.cs`,
> `EntidadeJuridica.cs` (ValidarCnae, OnBeforeExecutarPersistir), `EntidadeEmpresa.cs`, `EntidadeEmpresaLista.cs`,
> `Consulta/EntidadeEmpresaConsulta.cs`, `Empresa.cs` (ValidarEmpresa), `Entidade.cs` (Validate, ExecutarPersistir,
> PersistirEntidadeEmpresa, RetornarListaEmpresa, PersitirUsuarioAltEntEmpresa); tela `FEntidade.cs` (abas "&6 CNAE" e
> "&7 Empresa", ValidarExclusaoEmpresa, BinderEnableChanging).

## 1. Tabelas (conferidas no banco de dev em 2026-12-30)

| Tabela | Colunas | Chave / FKs |
|---|---|---|
| `GLOENTIDADEJURIDICACNAE` | IDGLOENTIDADEJURIDICACNAE int, IDGLOENTIDADE int, IDGLOCNAE int, CNAEPRINCIPAL smallint (default FALSO) — todas NOT NULL | PK IDGLOENTIDADEJURIDICACNAE; FK IDGLOENTIDADE → **GLOENTIDADEJURIDICA**; FK IDGLOCNAE → GLOCNAE |
| `GLOENTIDADEEMPRESA` | IDGLOEMPRESA int, IDGLOENTIDADE int, ATIVO smallint (NOT NULL, default FALSO), IDGLOUSUARIOINCLUSAO, IDGLOUSUARIOALTERACAO, DATAINCLUSAO, HORAINCLUSAO, DATAALTERACAO, HORAALTERACAO (anuláveis) | PK (IDGLOEMPRESA, IDGLOENTIDADE); FKs → GLOEMPRESA, GLOENTIDADE, GLOUSUARIO (×2) |

Dados de dev: 0 CNAEs de entidade (e nenhuma jurídica com IDGLOCNAEPRINCIPAL); 476 vínculos de empresa, todos da
empresa 1 e ativos; 1 empresa só (GLOEMPRESA). **Duas entidades (1001 e 10004, de 2026) não têm empresa: foram
incluídas pelo sistema novo, que hoje não grava o vínculo — o legado grava sempre (OP-EE-01).** Não há sequencial
`EntidadeJuridicaCnae` em GLOSEQUENCIAL; o gerador cria na primeira gravação, como o legado.

**Regra 18:** Cnae tem cadastro (PX-22). Empresa e Usuário vêm do login (exceção já registrada, PX-09/PX-10): o campo
Empresa usa o `Lookup` sem botão Info. **Regra 19:** nenhum enumerado. **Regra 21:** o parâmetro
`DisponibilizaEntidadeEmpresa` (PAR-18, hoje lacuna do RV-39; em dev = True) passa para esta tarefa, com teste para
os dois valores; o teto de lacunas desce de 55 para 54.

## 2. CNAEs (só pessoa jurídica)

| Id | Regra do legado | Mensagem |
|---|---|---|
| VAL-CN-01 | O mesmo CNAE não pode aparecer duas vezes na lista (EntidadeJuridicaCnae.ValidarItemUnico). | "Este CNAE já foi informado." |
| VAL-CN-02 | Com pelo menos um CNAE, nenhum marcado como principal (EntidadeJuridica.ValidarCnae). | "Deve ser MARCADO um CNAE como PRINCIPAL." |
| VAL-CN-03 | Mais de um marcado como principal. | "Deve ser marcado SOMENTE um CNAE como PRINCIPAL." |
| OP-CN-01 | Ao informar o CNAE da primeira linha (lista com um item), ele fica principal. | — |
| OP-CN-02 | Ao excluir e sobrar um só CNAE não principal, ele passa a principal (EntidadeJuridicaCnaeLista.DoRemove). | — |
| OP-CN-03 | Ao gravar, `GLOENTIDADEJURIDICA.IDGLOCNAEPRINCIPAL` recebe o CNAE principal, ou NULL sem CNAEs. | — |
| OP-CN-04 | Incluir, alterar e excluir as linhas junto com a entidade, na mesma transação; id pelo sequencial `EntidadeJuridicaCnae`. | — |

## 3. Empresas vinculadas

| Id | Regra do legado | Mensagem |
|---|---|---|
| OP-EE-01 | Ao **incluir** a entidade, grava o vínculo com a empresa logada (Ativo, usuário/data/hora de inclusão). Com `DisponibilizaEntidadeEmpresa` = True, grava também com as outras empresas **ativas do mesmo grupo a que o usuário tem acesso** (`VWLUSUARIOEMPRESA`, IdGrupo do login, IdUsuario, IdEmpresa ≠ logada, Ativo). | — |
| OP-EE-02 | Ao **alterar** a entidade, o vínculo da empresa logada recebe usuário/data/hora de alteração. | — |
| VAL-EE-01 | Ao alterar, entidade sem nenhuma empresa é recusada (Entidade.Validate, texto 7). | "Deve ser informado a empresa para a entidade cadastrada." |
| VAL-EE-02 | Empresa de outro grupo não entra (Empresa.ValidarEmpresa devolve false, sem mensagem). | ver ED-D2 |
| VAL-EE-03 | Empresa a que o usuário não tem acesso (`VWLUSUARIOEMPRESA`) é recusada (ObjetoNegocioMensagem.UsuarioEmpresaAcesso). | ver ED-D2 |
| VAL-EE-04 | Empresa repetida é recusada. | "Esta empresa já foi informada." |
| VAL-EE-05 | A empresa de um vínculo já gravado não pode ser trocada. | "NÃO é permitido alterar empresa após ter sido salvo." |
| VAL-EE-06 | Excluir um vínculo exige que um perfil do usuário tenha a empresa (GLOPERFILEMPRESA); só na tela no legado (ValidarExclusaoEmpresa, texto 5). | "O usuário logado '{0}' não tem permissão para excluir a empresa '{1}' selecionada. Verifique." |
| UI-EE-01 | A aba só aparece com a entidade já gravada (não na inclusão). | — |
| UI-EE-02 | Com `DisponibilizaEntidadeEmpresa` = True a grade fica **travada** (só leitura); com False, editável (BinderEnableChanging). | — |
| UI-EE-03 | Colunas da grade: Empresa (descrição) e Ativo. | — |

## 4. Decisões para aprovação

- **ED-D1 — tela:** as duas abas seguem o padrão de Endereços/Telefones/Contatos (grade, Incluir, Editar, Excluir e
  diálogo). CNAE: `Lookup tipo="cnae"` + "Principal". Empresa: `Lookup` de empresa (sem Info) + "Ativo".
- **ED-D2 — mensagens que o legado não tinha:** VAL-EE-02 (outro grupo) passa a recusar com "A empresa informada não
  pertence ao grupo da empresa logada." em vez de ignorar em silêncio; VAL-EE-03 usa "O usuário logado não tem acesso
  à empresa informada." (texto de ObjetoNegocioMensagem.UsuarioEmpresaAcesso não está no snapshot).
- **ED-D3 — defeito do legado na empresa repetida:** `Empresa.ValidarEmpresa` só compara com o **primeiro** item da
  lista (devolve true no primeiro diferente). Proponho conferir todos os itens, com a mesma mensagem — divergência
  intencional registrada.
- **ED-D4 — onde ficam as regras:** como no RV-38b, o diálogo confere antes de fechar e o servidor confere de novo ao
  gravar; VAL-EE-06, que no legado era só da tela, também passa a ser conferida no servidor.
- **ED-D5 — CNAE de "física tipo jurídica":** o legado mostra a aba também para física com característica de jurídica,
  mas a tabela só aceita entidade com registro jurídico (FK para GLOENTIDADEJURIDICA). Proponho mostrar a aba só para
  pessoa jurídica; registro como RV para conferir com o legado em execução.
- **ED-D6 — as duas entidades de dev sem empresa (1001, 10004):** não mexo nos dados. Com a VAL-EE-01, elas só voltam a
  gravar com uma empresa na lista; em dev PAR-18 = True trava a grade, então ficam como estão até alguém ajustar o
  parâmetro ou os dados. Daqui para a frente toda inclusão grava o vínculo (OP-EE-01).

## 5. Testes

- Serviço (SQLite): um teste por VAL/OP, com PAR-18 True e False (OP-EE-01, UI-EE-02).
- BancoReal com rollback: mapeamento das duas tabelas contra INFORMATION_SCHEMA; inclusão grava o vínculo da empresa
  logada; CNAE principal vai para IDGLOCNAEPRINCIPAL.
- Front (Vitest): validações do diálogo (VAL-CN-01..03, VAL-EE-04/05) e as regras de principal (OP-CN-01/02).
- Regra 21: manifesto com os arquivos do legado acima; PAR-18 sai de lacuna com os testes dos dois valores.
