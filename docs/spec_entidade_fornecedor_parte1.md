# Spec — Papel Fornecedor da Entidade (parte 1)

> **Versão:** 1.0 — aprovada pelo usuário em 2027-01-01 (FN-D1..FN-D7 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papel Fornecedor (etapa 2 da Entidade), depois do papel Representante ·
> **Data:** 2027-01-01
> **Legado:** `servidor/objeto de negócio/acesso.global/Fornecedor.cs` (520 l: construtor l. 43–44,
> `OnBeforeExecutarPersistir` l. 73–88, listas l. 94–125 e l. 366–399, `IdCategoria` l. 177),
> `FornecedorRepresentante.cs` (regras l. 48–70 e l. 111), `FornecedorConta.cs` (colunas l. 94–236, corte do
> favorecido l. 187–192), `FornecedorContaLista.cs` (`SetarFavorecidoDefault` l. 48–72);
> `cliente/.../aplicativo.acesso.global/FEntidade.cs` (aba `TabPageFornecedor` l. 3871–3984, inclusão de conta
> l. 15497–15519, `AtivarTabFornecedor` l. 18441–18447).

## 1. Objetivo

Fazer a aba **Fornecedor** da Entidade funcionar por completo, como no legado: os campos do fornecedor e as três
sub-abas, **1 Representante**, **2 Contas** e **3 Complemento**. Decisão do usuário em 2026-12-31: "Representante
antes, Banco como exceção". O papel Representante já está pronto (PR #127).

Como está hoje no sistema novo:
- Marcar o papel grava a `GLOFORNECEDOR` só com o id e Ativo. **Fornecedor de cotação fica 0**, mas no legado o
  padrão é 1 (construtor, l. 44). No dev, 94 dos 95 fornecedores têm cotação = 1.
- A aba mostra o aviso "em migração". O front tem campos que não existem no legado nem no banco: centro de custo,
  projeto, filiais do fornecedor e uma lista de contas com outro formato.

**Regra 18 (FKs):**
- Categoria (`GLOCATEGORIA`) e Condição de pagamento (`GLOCONDICAOPAGAMENTO`): cadastros prontos.
- Representante (`GLOREPRESENTANTE`): pronto (PR #127).
- Usuário de inclusão e alteração: vem do login (exceção PX-10).
- **Banco (`GLOBANCO`): sem cadastro. Exceção aprovada (PX-12):** busca só leitura, sem botão Info, até a tarefa
  da tela de Banco, que entra junto com a cobrança.

**Regra 19:** não há enumerado. O Tipo conta é texto livre (varchar 20) no legado, sem lista.
**Regra 20:** Categoria e Condição usam os `Lookup` que já existem, com Info. Representante usa o `Lookup`
`representante` (novo no PR #127). Banco ganha um `Lookup` `banco` sem cadastro (sem Info).
**Regra 21:** as quatro classes não leem parâmetro. A validação do tipo específico do fornecedor (PAR-54) já está
coberta. O teto de lacunas não muda (44).
**Regra 22:** não é cadastro: é um papel dentro da tela da Entidade, como o Cliente e o Representante.

## 2. Banco (banco de dev)

| Tabela | Linhas no dev | Colunas |
|---|---|---|
| `GLOFORNECEDOR` | 95 | IDGLOFORNECEDOR (PK = id da entidade), ATIVO, IDGLOCATEGORIA, CODIGOALTERNATIVO vc20, IDGLOCONDICAOPAGAMENTO, FORNECEDORCOTACAO, CONTACONTABIL vc20, auditoria de inclusão e alteração |
| `GLOFORNECEDORREPRESENTANTE` | 0 | IDGLOFORNECEDOR + IDGLOREPRESENTANTE (PK composta) |
| `GLOFORNECEDORCONTA` | 0 | IDGLOFORNECEDORCONTA (PK, sequencial), IDGLOFORNECEDOR, IDGLOBANCO **não nulo**, AGENCIA vc4 **não nulo**, DIGITOAGENCIA vc1 **não nulo**, CONTACORRENTE vc10 **não nulo**, DIGITOCONTA vc2 **não nulo**, FAVORECIDO vc50, TIPOCONTA vc20, CPFCNPJFAVORECIDO vc20, COMPLEMENTO vc50 |
| `GLOFORNECEDORFILIAL` | 0 | fora desta tarefa (ver FN-D7) |
| `GLOBANCO` | 142 (3 inativos) | IDGLOBANCO, DESCRICAO, ATIVO e mais 27 colunas de boleto, remessa e retorno |

Nos 95 fornecedores: categoria, condição e conta contábil estão todas vazias; 94 têm nº alternativo.
Não precisa de SQL novo.

## 3. Regras do legado

**Fornecedor**
- **VAL-FN-01 (categoria analítica):** o setter `IdCategoria` chama `SetInfoTipoEntidade.ValidarCategoria`, a mesma
  regra do cliente e do representante. Categoria que não existe é recusada; categoria sintética recebe "Categoria
  deve ser do tipo 'analítico'.".
- **OP-FN-01 (inclusão):** marcar o papel e gravar cria a linha com Ativo = 1, Fornecedor de cotação = 1, os campos
  informados e o usuário, a data e a hora de inclusão (`OnBeforeExecutarPersistir`).
- **OP-FN-02 (alteração):** gravar de novo atualiza os campos e o usuário, a data e a hora de alteração.
- **OP-FN-03 (desmarcar o papel):** exclui o fornecedor com as listas dele (representantes e contas).

**Sub-aba 1 Representante** (grade com uma coluna, "Representante")
- **VAL-FN-02:** "O representante informado deve ser diferente do cadastro da entidade ({0}) selecionada." O `{0}`
  é o id da entidade.
- **VAL-FN-03:** "Este representante já foi informado."
- **VAL-FN-04:** "NÃO é permitido alterar representante após ter sido salvo."
- A busca do legado (`IRepresentanteConsulta`) só mostra entidades que são representantes.

**Sub-aba 2 Contas** (grade). As colunas, na ordem do legado:

| Ordem | Coluna | Título no legado |
|---|---|---|
| 0 | IDGLOBANCO | Banco |
| 1 | AGENCIA | Agência |
| 2 | DIGITOAGENCIA | Dígito ag. |
| 3 | CONTACORRENTE | Conta |
| 4 | DIGITOCONTA | Dígito conta |
| 5 | TIPOCONTA | Tipo conta |
| 6 | FAVORECIDO | Favorecido |
| 7 | CPFCNPJFAVORECIDO | CPF/CNPJ fav. |
| 8 | COMPLEMENTO | Complemento |

- **OP-FN-04 (favorecido padrão):** ao incluir uma linha na grade, o legado preenche o Favorecido com o nome da
  entidade (cortado em 50 caracteres) e o CPF/CNPJ fav. com o CPF ou CNPJ da entidade. O usuário pode trocar os dois.
- **VAL-FN-05:** o Favorecido digitado também é cortado em 50 caracteres (setter, l. 187–192).
- Banco, Agência, Dígito ag., Conta e Dígito conta são obrigatórios no banco (não nulos). O legado não tem mensagem: a
  gravação falha com erro de banco.
- O id da conta vem do sequencial (`AutoSequencial("IdFornecedorConta")`).

**Sub-aba 3 Complemento**
- **UI-FN-01:** só o quadro "Usuário" (inclusão e alteração, só leitura). Fica escondido enquanto o fornecedor está
  sendo incluído (`AtivarTabFornecedor`, l. 18447).

**Campos da aba:** Categoria, Condição de pagamento, Nº alternativo (`CODIGOALTERNATIVO`), "Fornecedor de cotação"
e Ativo. A conta contábil (`CONTACONTABIL`) não aparece na aba.

## 4. Decisões para aprovação

- **FN-D1: aba Fornecedor na tela da Entidade, como no legado.** Os cinco campos e as três sub-abas. Substitui o
  aviso "em migração". Saem do front os campos inventados: centro de custo, projeto, filiais do fornecedor e o
  formato antigo das contas.
- **FN-D2: os dados vão junto com a gravação da Entidade, como no Cliente e no Representante.** Um bloco
  `fornecedor` com os campos, a lista de representantes e a lista de contas. Regras da gravação:
  - Marcou o papel: cria ou atualiza a linha do fornecedor.
  - Desmarcou: exclui o fornecedor, as contas e os representantes dele.
  - Lista que não vem no pedido: o servidor não mexe no que está gravado (o mesmo padrão dos endereços).
  - O fornecedor novo nasce com **Fornecedor de cotação = 1**, como o legado. Isso corrige o padrão errado de hoje.
  - Uma leitura própria, `GET /api/Entidade/{id}/fornecedor`, como a do Cliente e a do Representante.
- **FN-D3: representantes com as três regras do legado, com os mesmos textos.** O representante precisa existir na
  `GLOREPRESENTANTE`; se não existir, a mensagem é a padrão de "não cadastrado". A VAL-FN-04 (não trocar o
  representante de uma linha gravada) fica só no diálogo. No servidor a linha é a própria chave, então trocar o
  representante chega como exclusão da linha antiga mais inclusão da nova. É o mesmo tratamento da aba Filial do
  Cliente.
- **FN-D4: contas com mensagens novas para os campos obrigatórios.** No legado, falta de Banco, Agência, Dígito ag.,
  Conta ou Dígito conta dá erro de banco. Proponho "Deve ser informada a agência.", "Deve ser informado o dígito da
  agência.", "Deve ser informada a conta.", "Deve ser informado o dígito da conta." e "Deve ser informado o
  banco." (a coluna `IDGLOBANCO` também é não nula). O favorecido padrão
  (OP-FN-04) é preenchido na tela, ao incluir a linha, como no legado. O servidor corta o favorecido em 50
  caracteres. O id vem do `GeradorSequencial` ("FornecedorConta"), como o do Cliente SPC.
- **FN-D5: Banco como exceção PX-12 e correção da classe Banco (RV-65).** Conferi de novo o RV-65: as colunas que a
  classe usa existem no banco, mas com nomes trocados. A propriedade `Nome` grava na `DESCRICAO`, e a `Codigo` grava
  na `CODIGOBANCOCOBRANCA`, que é o código do banco de cobrança e não o código do banco. Corrijo para os nomes do
  legado, `Descricao` e `CodigoBancoCobranca`, e acerto o texto do RV-65. Faço também a busca de bancos
  (`GET /api/Banco/lookup`): só ativos, e o código exato acha também um inativo, como nas outras buscas. Na grade, o
  banco usa o `Lookup` `banco`, sem botão Info. A tela de Banco fica na PX-12.
- **FN-D6: a sub-aba Complemento fica escondida enquanto o fornecedor não está gravado**, como no legado.
- **FN-D7: fica fora desta tarefa, com registro.**
  - Filiais do fornecedor (`GLOFORNECEDORFILIAL`): não estão na tela da Entidade do legado. São mantidas por outras
    telas (`FEntidadeFilialBase` e `FManutencaoFornecedorContaContabil`) e dependem do plano contábil (PX-14).
    Registro um RV.
  - Conta contábil do fornecedor: não aparece na aba do legado. Continua gravada como está.
  - Trava de exclusão de um fornecedor usado em outros módulos (documentos, compras): no legado, tirar o papel de um
    fornecedor em uso dá erro de banco. Registro um RV, para tratar quando esses módulos forem migrados.

## 5. Testes previstos

- Serviço: um teste para cada VAL-FN e OP-FN, inclusive o padrão de cotação = 1, as listas que não vêm no pedido,
  o corte do favorecido e a exclusão em cascata.
- Banco de dev, com rollback: o mapeamento das quatro tabelas comparado com o banco real; marcar e desmarcar o papel
  numa entidade real, com uma conta e um representante.
- Front: a aba, as duas grades e o favorecido padrão ao incluir a linha.
- A busca de bancos comparada com a `GLOBANCO` (só leitura).

## 6. Implementação — o que ficou diferente da spec

- A `DESCRICAO` do `GLOBANCO` tem 200 caracteres no banco; o mapeamento antigo dizia 100. Corrigido junto com o RV-65.
- O diálogo do representante tem uma mensagem só de tela quando o representante fica vazio: "Deve ser informado o
  representante." (no legado a grade não aceita a linha vazia). O servidor ignora a falta, porque só recebe ids.
- A grade de listas do Cliente (`ListaGrade`) passou a aceitar o caminho da lista no formulário, para servir às grades
  do Fornecedor sem copiar o componente. É uma extensão genérica, sem regra de negócio.
- Registrados para revisão: RV-66 (filiais do fornecedor) e RV-67 (trava de exclusão de fornecedor usado em outros
  módulos). A PX-12 agora cita a exceção aprovada.
