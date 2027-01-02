# Spec — Papéis Intermediador comercial e Agência da Entidade

> **Versão:** 1.0 — aprovada pelo usuário em 2027-01-02 (IA-D1..IA-D7 como propostas)
> **Módulo:** MOD-02 (AcessoGlobal) · **Item:** papéis comuns da Entidade, tarefa 2 de 5 (etapa 2 da Entidade)
> **Data:** 2027-01-02
> **Legado:** `servidor/objeto de negócio/acesso.global/IntermediadorComercial.cs` (367 l: construtor l. 39–42,
> `OnBeforeExecutarPersistir` l. 70–86, `ExecutarPersistir` l. 91–95, `ExecutarExcluir` l. 100–130, `IdCategoria`
> l. 155–170), `IntermediadorComercialFilial.cs` (172 l: construtor l. 29–32, `Validate` l. 50–69, `Ativo` l. 127–140,
> `Retornar` l. 160–167), `Agencia.cs` (345 l: construtor l. 35–38, `OnBeforeExecutarPersistir` l. 66–82);
> `cliente/.../aplicativo.acesso.global/FEntidade.cs` (aba `TabPageAgencia` l. 6829–7213, `TabPageIntermediador`
> l. 14443–14810; `binderControlAgencia_BeforeAction` l. 15622–15635; `binderControlIntermediador_BeforeAction`
> l. 15726–15730 e `_AfterAction` l. 15924–15933; `binderControlIntermediadorFilial_StateChanged` l. 16769–16774;
> `SetBinderControlIntermediadorFilial` l. 17130–17138; `AtivarTabAgencia` l. 18480–18487; `AtivarTabIntermediador`
> l. 18643–18651).

## 1. Objetivo

Tarefa 2 do plano dos papéis comuns (aprovado em 2027-01-01). Hoje, marcar Intermediador comercial ou Agência grava
só o indicador na `GLOENTIDADE` (`INTERMEDIADORCOMERCIAL`, `AGENCIABANCARIA`). A linha do papel não é criada e a aba
mostra "em migração". No legado, marcar o papel e gravar sempre cria a linha, com o id da entidade.

**Regra 18:** as FKs são a categoria (`GLOCATEGORIA`, pronta; só Intermediador), a filial (`GLOFILIAL`, vem do login),
o banco (`GLOBANCO`, só Agência: exceção PX-12 já aprovada, busca só leitura sem botão Info, como no Fornecedor) e o
usuário de inclusão e alteração (`GLOUSUARIO`, do login, exceção PX-10). Nenhum cadastro novo antes.
**Regra 19:** não há enumerado.
**Regra 20:** categoria pelo `Lookup` `categoria`; banco pelo `Lookup` `banco`. O `Lookup` `agencia`, que a tela de
Caixa/Banco já usa (hoje sem botão Info, pendência RV-29), passa a ter o botão Info, que abre a Entidade.
**Regra 21:** as três classes não leem parâmetro. O teto de lacunas não muda (44).
**Regra 22:** não são cadastros: são papéis dentro da tela da Entidade.

## 2. Banco (banco de dev)

| Tabela | Colunas | Linhas | Quem aponta para ela |
|---|---|---|---|
| `GLOINTERMEDIADORCOMERCIAL` | IDGLOINTERMEDIADORCOMERCIAL int NN, IDGLOCATEGORIA int, ATIVO smallint NN, auditoria | 0 | a filial dele, `VENDOCUMENTO`, `VENTIPODOCUMENTO` |
| `GLOINTERMEDIADORCOMERCIALFILIAL` | IDGLOINTERMEDIADORCOMERCIAL int NN, IDGLOFILIAL int NN, ATIVO smallint NN, IDENTIFICACAOINTERMEDIADOR varchar(60) | 0 | — |
| `GLOAGENCIA` | IDGLOAGENCIA int NN, IDGLOBANCO int NN, **NUMERO varchar(4) NN**, DIGITO varchar(1), **DESCRICAO varchar(100) NN**, ATIVO smallint NN, auditoria | 1 | `FINCONTABANCARIA.IDGLOAGENCIA` |

Auditoria = IDGLOUSUARIOINCLUSAO, DATAINCLUSAO, HORAINCLUSAO, IDGLOUSUARIOALTERACAO, DATAALTERACAO, HORAALTERACAO
(anuláveis). O id é o da entidade (sem `GLOSEQUENCIAL`). Não precisa de SQL novo.

## 3. Regras do legado

**Intermediador comercial**
- **VAL-IC-01 (categoria analítica):** a mesma regra do cliente (`SetInfoTipoEntidade.ValidarCategoria`).
- **OP-IC-01 (inclusão e alteração):** Ativo = 1 no novo; categoria, Ativo e a auditoria de inclusão ou alteração.
- **OP-IC-02 (filial logada):** gravar o intermediador grava também a linha dele na filial logada
  (`ExecutarPersistir` → `PersistirIntermediadorFilial`, chave intermediador + `Ambiente.IdFilial`). A aba mostra só
  essa linha, no quadro "Ativo na filial" com o campo "Identificação da empresa no intermediador".
- **VAL-IC-02 (identificação):** com "Ativo na filial" marcado, a identificação é obrigatória e tem no mínimo 2
  caracteres: "Deve ser informado a identificação da empresa no intermediador comercial." e "A identificação da empresa
  no intermediador comercial, deve ter no MÍNIMO 2 (dois) caracteres." (`Validate`). Desmarcar limpa a identificação
  (setter `Ativo`). Na linha nova, "Ativo na filial" começa desmarcado (construtor).
- **OP-IC-03 (desmarcar o papel):** exclui as linhas de todas as filiais e depois o intermediador (`ExecutarExcluir`).
  Se um documento ou tipo de documento de venda apontar para ele, o legado falha com erro de FK do banco.

**Agência**
- **OP-AG-01 (inclusão e alteração):** Ativo = 1 no novo; banco, número, dígito, nome (DESCRICAO), Ativo e a auditoria.
- **VAL-AG-01 (obrigatórios):** banco, número e nome não aceitam nulo no banco. O legado não tem mensagem: gravar sem
  eles dá erro de banco.
- **OP-AG-02 (aviso do dígito):** ao gravar uma agência ativa, de uma entidade ativa, sem dígito, a tela avisa, sem
  impedir: "Para geração do boleto e arquivo de remessa é necessário informar o dígito da agência bancária,\r\ncaso for
  utilizar estes processos." (`binderControlAgencia_BeforeAction`).
- **OP-AG-03 (desmarcar o papel):** exclui a linha. Se uma conta bancária (`FINCONTABANCARIA`) usar a agência, o legado
  falha com erro de FK do banco.
- **UI-AG-01:** a aba tem Banco, Nome, Número/Dígito, Ativo e o quadro "Dados do usuário". No legado, o quadro olha o
  estado do binder do **Comissionado** (`AtivarTabAgencia`, l. 18485), um engano de cópia; a intenção, como nas outras
  abas, é escondê-lo enquanto a agência está sendo incluída.

## 4. Decisões para aprovação

- **IA-D1: uma aba para cada papel, como no legado**, no lugar do aviso "em migração".
  - Intermediador: Categoria, Ativo, o quadro "Ativo na filial" (só a filial logada) com a Identificação, e o quadro
    de usuário.
  - Agência: Banco (`Lookup` `banco`, sem Info), Nome, Número, Dígito, Ativo e o quadro de usuário.
  - O quadro de usuário fica escondido enquanto o papel não foi gravado (UI-AG-01 pela intenção, não pelo engano).
- **IA-D2: os dados vão junto com a gravação da Entidade**, como nos outros papéis: `SalvarEntidadeDto.Intermediador`
  e `.Agencia`. Marcou → cria ou atualiza; desmarcou → exclui. Bloco ausente: só cria com os padrões ao marcar, e não
  mexe no gravado. Na Agência, bloco ausente com papel marcado e sem linha gravada é recusado pelos obrigatórios.
- **IA-D3: mensagens novas para os obrigatórios da agência:** "Deve ser informado o banco.", "Deve ser informado o
  número da agência." e "Deve ser informado o nome da agência.". Banco que não existe: a mensagem padrão de não
  cadastrado. O servidor corta número (4), dígito (1), nome (100) e identificação (60).
- **IA-D4: os avisos sem impedir (OP-AG-02) voltam na resposta da gravação**, como o aviso do contador (PC-D5), com o
  texto do legado.
- **IA-D5: tirar o papel Agência de uma agência usada em conta bancária é recusado com mensagem nova:** "A agência está
  vinculada a contas bancárias e não pode ser excluída." A tela de Caixa/Banco já grava essas contas, então a trava
  vale agora. A `FINCONTABANCARIA` é mapeada no Acesso Global só com a chave e a agência, para essa leitura.
- **IA-D6: a trava do Intermediador fica para quando o módulo de Venda for migrado**, registrada como RV (como o RV-67
  do Fornecedor): `VENDOCUMENTO` e `VENTIPODOCUMENTO` não estão no sistema novo.
- **IA-D7: o `Lookup` `agencia` ganha o botão Info, que abre a Entidade**, e sai a pendência RV-29 dele.

## 5. Tela

- **Intermediador comercial:** Categoria — `<Lookup tipo="categoria">`, opcional; Ativo, padrão marcado; quadro
  "Ativo na filial" (caixa de marcação, padrão desmarcada) com "Identificação da empresa no intermediador" (até 60,
  obrigatória e com 2 caracteres ou mais quando marcado; desmarcar limpa); quadro "Usuário".
- **Agência:** Banco — `<Lookup tipo="banco">` (obrigatório); Nome (até 100, obrigatório); Número (até 4,
  obrigatório); Dígito (até 1); Ativo, padrão marcado; quadro "Usuário".

## 6. Servidor

- Entidades `IntermediadorComercial`, `IntermediadorComercialFilial`, `Agencia` (POCOs) e `ContaBancariaAgencia` (só
  leitura, `FINCONTABANCARIA`), com mappings Fluent API e DbSets.
- `EntidadeIntermediadorAgenciaService`: `SincronizarIntermediadorAsync`, `SincronizarAgenciaAsync`, `Obter…`,
  `AvisoAgenciaAsync`, `MotivoNaoExcluirAsync` (agência) e `ExcluirAsync`.
- `EntidadeService`: chama o serviço nos papéis, na exclusão e nos avisos da gravação.
- `EntidadeController`: `GET {id}/intermediador` (com a linha da filial logada) e `GET {id}/agencia`.

## 6a. Notas da implementação

- O código dos dois papéis ficou na classe parcial `EntidadePapeisSimplesService`
  (`EntidadePapeisSimplesService.IntermediadorAgencia.cs`), no lugar de um `EntidadeIntermediadorAgenciaService`
  separado: reaproveita a categoria, a auditoria e o usuário dos papéis Prospecto, Outro e Contador, e o `EntidadeService`
  continua com uma só dependência para os papéis simples.
- `MotivoNaoExcluirAsync` desse serviço passou a responder pelo contador e pela agência (o primeiro que travar).
- A trava do IA-D6 foi registrada como RV-68 no `tasks.md` do MOD-05.
- Na tela, "Ativo na filial" desmarcado desabilita a Identificação, além de limpá-la; a mensagem do mínimo de 2
  caracteres aparece no próprio campo (o servidor confere de novo na gravação).
- O banco é escolhido pela busca `banco` do catálogo, a mesma do Fornecedor (sem botão Info, PX-12).

## 7. Testes

- Unidade (SQLite): para cada papel, inclusão com padrões e com dados; alteração com auditoria; desmarcar exclui;
  bloco ausente não mexe no gravado; leitura com nomes dos usuários.
  - Intermediador: categoria inexistente e sintética; a linha da filial logada (nova desmarcada, identificação vazia e
    com 1 caractere recusadas, desmarcar limpa a identificação); desmarcar o papel tira as linhas de todas as filiais.
  - Agência: cada obrigatório; banco não cadastrado; cortes de tamanho; aviso do dígito (ativa com entidade ativa, e
    os casos sem aviso); desmarcar com conta bancária recusa.
- Banco de dev (com rollback): colunas das quatro tabelas; marcar e desmarcar os dois papéis numa entidade real; a
  agência que já existe no dev aparece na busca com o botão Info.
- Front (Vitest): conversão dos blocos; identificação limpa ao desmarcar "Ativo na filial"; o quadro de usuário; guarda
  de fonte de que as abas usam os `Lookup` e não têm mais "em migração"; o catálogo do `agencia` sem a pendência.
