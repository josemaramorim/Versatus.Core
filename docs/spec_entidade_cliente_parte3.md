# Spec — Papel Cliente da Entidade, parte 3: aba Filial (filiais onde o cliente está disponível)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-31 (CL3-D1..CL3-D4 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papel Cliente, parte 3 (etapa 2 da Entidade) · **Data:** 2026-12-31
> **Legado:** `ClienteFilial.cs` (742 l: `ValidarFilialUnica` l. 118–129, setter de `IdFilial` l. 186–205, `Ativo`
> l. 365, `NomeFilial` l. 596, `OnBeforeExecutarPersistir` l. 85–96), `ClienteFilialLista.cs`; `FEntidade.cs` (aba
> "&7 Filial", `gridFormEditorFilial` l. 3446–3471; `ControlarTabFilial` l. 16967–16974;
> `ValidarExclusaoFilialCliente` l. 17156–17185); `Consulta/FilialConsulta.cs` (`vwFilial`)

## 1. Objetivo

Hoje a sub-aba Filial do Cliente mostra "em migração". No legado ela é uma grade, "Lista de filial onde o cliente está
disponível", com as linhas de `GLOCLIENTEFILIAL` do cliente: incluir uma filial deixa o cliente disponível nela, e a
coluna Ativo liga ou desliga. Esta parte torna essa grade editável, gravada com a Entidade, numa transação só.

Os campos por filial (rotas, área de venda, portador, projeto, comissionado) **não** estão nesta grade. Eles continuam
na aba Informação e Financeiro, só da filial logada (parte 1, CL-D2). A linha nova de outra filial nasce com eles
vazios, como a do PAR-19 (`DisponibilizarClienteFilial`, parte 1).

**Regra 18:** a FK é a Filial (`GLOFILIAL`), que não tem cadastro no sistema novo: é a exceção já registrada **PX-09**
(Empresa/Filial vêm do login, RV-12). O plano contábil (`IDGLOPLANOCONTABIL`, PX-14), que o plano previa como exceção
nesta parte, **não aparece** na tela do legado e não entra.
**Regra 19:** não há enumerado.
**Regra 20:** a filial usa o `Lookup` com um tipo novo `filial` no catálogo, sem botão Info (cadastro pendente, PX-09).
**Regra 21:** `ClienteFilial.cs` não lê parâmetro nestas regras. O único é `UsaTrocarComissionado`, da troca do
comissionado, já registrado no RV-58. A tela (`ValidarExclusaoFilialCliente`) não lê parâmetro. O total e o teto de
lacunas não mudam.
**Regra 22:** não se aplica. É uma lista dentro do cliente.

## 2. Banco (banco de dev)

`GLOCLIENTEFILIAL` já está mapeada (parte 1). PK (`IDGLOCLIENTE`, `IDGLOFILIAL`), sem sequencial. Nenhuma tabela
aponta para ela e não há triggers. No dev há **uma** filial (ativa), **uma** empresa e 382 linhas em
`GLOCLIENTEFILIAL`, nenhum cliente com mais de uma filial. `GLOUSUARIOFILIAL` (`IDGLOUSUARIO`, `IDGLOFILIAL`,
`IDGLOEMPRESA`) tem 4 linhas: são as filiais a que cada usuário tem acesso. O sistema novo ainda não a mapeia.

## 3. Regras do legado

| ID | Regra | Mensagem (legado) | Onde |
| :--- | :--- | :--- | :--- |
| VAL-CF-01 | Mesma filial duas vezes na lista (`ValidarFilialUnica`) | "Esta filial já foi informada." | diálogo e servidor |
| VAL-CF-02 | Filial de uma linha já gravada não pode ser trocada (setter de `IdFilial`) | "Não é permitido alterar a filial após ter sido salva." | diálogo e servidor |
| VAL-CF-03 | Só exclui a linha de uma filial a que o usuário logado tem acesso (`GLOUSUARIOFILIAL`) | texto do arquivo de idiomas, que não temos (item 4, com o usuário e a filial) — nova (CL3-D2): "O usuário {id} não tem acesso à filial {id}; a filial não pode ser retirada do cliente." | tela e servidor |
| VAL-CF-04 | Filial obrigatória e cadastrada (coluna da PK) — sem mensagem no legado | nova: "Deve ser informada a filial." / "A filial informada não está cadastrada." | diálogo e servidor |
| OP-CF-01 | Linha nova: Ativo ligado (construtor), usuário, data e hora de inclusão do logado, `IdOrigem` = cliente e `IdProcessoOrigem` = 1106 (`ObjectGenerator`), saldos 0 — o mesmo da linha criada na parte 1 | — | servidor |
| OP-CF-02 | Linha gravada: só o Ativo muda; os demais campos ficam como estão | — | servidor |
| OP-CF-03 | Linha tirada da lista: exclui | — | servidor |
| OP-CF-04 | A aba só aparece com o registro carregado (`ControlarTabFilial`: ação Carregar), não na inclusão da entidade | — | tela |

**Grade (ColunaGrade, nesta ordem):** Filial (código, lookup `vwFilial`) · Descrição (`NomeFilial`, só leitura) ·
Ativo.

## 4. Decisões para aprovação

**CL3-D1 — a linha da filial logada.** A filial logada também é editada pela parte 1 (rotas, portador e o resto, na
aba Informação e Financeiro). Se a grade a excluir, a mesma gravação estaria alterando uma linha e excluindo-a. No
legado os dois lados usam objetos diferentes, e o resultado depende da ordem em que o Gentle grava. Proposta: a linha
da filial logada **não pode ser excluída** pela grade, com a mensagem nova "A filial logada não pode ser retirada do
cliente; entre em outra filial para retirá-la." O Ativo dela pode ser desligado, como no legado.

**CL3-D2 — acesso do usuário à filial (VAL-CF-03).** A regra é da tela do legado, e o texto da mensagem está no arquivo
de idiomas, que não temos. Proposta: aplicar na tela e também no servidor, lendo `GLOUSUARIOFILIAL` (novo mapeamento,
só leitura), com a mensagem nova acima. Fica registrada a troca de texto quando o arquivo de idiomas aparecer.

**CL3-D3 — quais filiais aparecem no Lookup.** O legado usa a consulta `vwFilial` sem filtro de empresa no código do
lookup. Proposta: listar as filiais **ativas de todas as empresas**, com código e nome, como a `vwFilial`. Como o dev só
tem uma filial, registro um RV para conferir o filtro com a base de homologação.

**CL3-D4 — quando a aba aparece (OP-CF-04).** Proposta: a aba Filial aparece quando a entidade já está gravada
(alteração), como no legado. Para um cliente marcado agora numa entidade já gravada, a grade mostra a linha que será
criada para a filial logada só depois de salvar (a parte 1 a cria ao gravar). Na inclusão de uma entidade nova, a aba
fica escondida.

## 5. Tela

- Sub-aba "7. Filial": grupo "Lista de filial onde o cliente está disponível", grade (Filial · Descrição · Ativo), com
  Incluir, Editar e Excluir (duplo clique edita). Diálogo "Filial": Filial (`Lookup tipo="filial"`, travado numa linha
  gravada — VAL-CF-02) e Ativo.
- Excluir confere VAL-CF-03 e CL3-D1 antes de tirar a linha.
- A lista vai junto com a Entidade ao salvar, dentro de `cliente.filiais`. Sem `filiais` no corpo, o servidor não mexe
  (como as listas da parte 2).

## 6. Servidor

- `GET api/Entidade/{id}/cliente` passa a trazer `filiais`: id da filial, nome, Ativo e se é a filial logada.
- `SalvarClienteDto.Filiais` (lista ou nulo). A parte 1 continua gravando os campos da filial logada; a grade só cria,
  liga/desliga e exclui linhas.
- `GET api/Organizacao/filiais/lookup` (ou o equivalente que o catálogo usar): filiais ativas, código e nome (CL3-D3).
- `GLOUSUARIOFILIAL` mapeada só para leitura (`UsuarioFilial`).

## 6a. Notas da implementação

- **VAL-CF-02 no servidor:** a linha da grade é a própria filial (PK cliente + filial). Trocar a filial de uma linha
  gravada chega ao servidor como exclusão da antiga mais inclusão da nova, e a exclusão passa por CL3-D1 e VAL-CF-03. A
  mensagem "Não é permitido alterar a filial após ter sido salva." fica no diálogo, que trava a filial da linha gravada.
- **OP-CF-04 / CL3-D4:** a sub-aba Filial fica desabilitada (não some) enquanto o cliente não está gravado, para não
  mudar a ordem das sub-abas; ao abrir, mostra "As filiais aparecem depois que o cliente for gravado." O servidor
  ignora a grade de um cliente novo.
- **VAL-CF-03 na tela:** a leitura traz as filiais do usuário logado e o código dele (`FiliaisUsuario`, `IdUsuarioLogado`),
  para a tela recusar antes, com a mesma mensagem do servidor.
- RV-62 (filtro do lookup por empresa) e RV-63 (texto do arquivo de idiomas) registrados no tasks.md.

## 7. Testes

- Unidade (servidor): VAL-CF-01..04, OP-CF-01..03, CL3-D1, lista nula não mexe, e a linha logada continua recebendo os
  campos da parte 1 na mesma gravação.
- Banco real com rollback: mapeamento de `GLOUSUARIOFILIAL`; numa entidade real com cliente, desligar e religar o Ativo
  da filial logada; o lookup de filiais devolve a filial do dev; recusa de filial inexistente.
- Front (lógica do diálogo): VAL-CF-01, 02 e 04, CL3-D1, VAL-CF-03 com a lista de filiais do usuário, corpo enviado.
- Trava (raw source): a grade usa `<Lookup tipo="filial"`.
