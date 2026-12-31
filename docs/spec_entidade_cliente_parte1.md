# Spec — Papel Cliente da Entidade, parte 1 (campos do cliente, da filial e da empresa)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-30 (CL-D1..CL-D9 como propostas)
> **Escopo:** MOD-02 (Acesso Global), etapa 2 da Entidade, papel Cliente (PX-26). Plano redividido em 2026-12-30
> ("Por tabela: campos, grades, filiais"): parte 1 = campos; parte 2 = as seis grades; parte 3 = aba Filial.
> **Legado de referência:** `servidor/objeto de negócio/acesso.global/Cliente.cs`, `ClienteFilial.cs`,
> `ClienteEmpresa.cs`; `cliente/cliente.aplicativo/aplicativo.acesso.global/FEntidade.cs` (aba Cliente, linhas
> 2394–3870 e eventos 16014–16045, 15420–15444, 18421–18436).

## 1. O que o legado faz

A aba Cliente do FEntidade tem um cabeçalho e 8 sub-abas, ligadas a **três** objetos:

| Ligação (binder) | Tabela | Linha |
|---|---|---|
| `binderControlCliente` | GLOCLIENTE | a do cliente |
| `binderControlClienteF` | GLOCLIENTEFILIAL | a da **filial logada** (`ClienteFilial` = `GetFilialLogada`) |
| `binderControlClienteE` | GLOCLIENTEEMPRESA | a da **empresa logada** |

### 1.1 Campos da parte 1

| Onde na tela | Campo | Tabela.coluna | Tipo no banco |
|---|---|---|---|
| Cabeçalho | Categoria | GLOCLIENTE.IDGLOCATEGORIA | FK GLOCATEGORIA |
| Cabeçalho | Conceito | GLOCLIENTE.IDGLOCLIENTECONCEITO | FK GLOCLIENTECONCEITO |
| Cabeçalho | Nº alternativo | GLOCLIENTE.CODIGOALTERNATIVO | varchar(20) |
| Cabeçalho | Inscrição produtor rural | GLOCLIENTE.INSCRICAOPRODUTOR | varchar(15) |
| Cabeçalho | Ativo | GLOCLIENTE.ATIVO | smallint, not null |
| 1 Informação | Área de venda | GLOCLIENTEFILIAL.IDGLOAREAVENDA | FK (área, filial) |
| 1 Informação | Rota de venda | GLOCLIENTEFILIAL.IDGLOROTAVENDA | FK (rota, filial) |
| 1 Informação | Rota de entrega | GLOCLIENTEFILIAL.IDGLOROTAENTREGA | FK (rota, filial) |
| 1 Informação | Comissionado padrão | GLOCLIENTEFILIAL.IDGLOCOMISSIONADO | FK (comissionado, filial) |
| 1 Informação | Projeto | GLOCLIENTEFILIAL.IDGLOPROJETOS | FK (projeto, filial) |
| 1 Informação | Condição de pagamento preferencial | GLOCLIENTEEMPRESA.IDGLOCONDICAOPAGAMENTO | FK GLOCONDICAOPAGAMENTO |
| 1 Informação | Meio de publicidade | GLOCLIENTEEMPRESA.IDGLOMEIOPUBLICIDADE | FK GLOMEIOPUBLICIDADE |
| 1 Informação | Tipo frete | GLOCLIENTE.IDTIPOFRETE | FK GLOTIPOENUMERADO (grupo 18) |
| 1 Informação | Enviar CND Estadual NF-e | GLOCLIENTE.ENVIARCNDNFE | smallint, not null |
| 1 Informação | Obrigatório informar pedido compra (B2B) | GLOCLIENTE.OBRIGATORIORECEBERPEDIDOCOMPRAB2B | smallint, not null |
| 2 Financeiro | Portador padrão | GLOCLIENTEFILIAL.IDGLOPORTADOR | FK (portador, filial) |
| 2 Financeiro | Rota cobrança | GLOCLIENTEFILIAL.IDGLOROTACOBRANCA | FK (rota, filial) |
| 2 Financeiro | Dia cobrança | GLOCLIENTE.IDDIASEMANACOBRANCA | FK GLOTIPOENUMERADO (grupo 163) |
| 2 Financeiro | Hora | GLOCLIENTE.HORACOBRANCA | datetime |
| 2 Financeiro | Aplicar o item financeiro padrão? | GLOCLIENTE.ITEMFINANCEIROPADRAO | smallint |
| 2 Financeiro | Imóvel | GLOCLIENTE.IDIMOVEL | FK GLOTIPOENUMERADO (grupo 543) |
| 2 Financeiro | Valor locação | GLOCLIENTE.VALORALUGUEL | numeric(23,8) |
| 2 Financeiro | Descritivo de outras rendas | GLOCLIENTE.TIPOOUTRARECEITA | varchar(30) |
| 2 Financeiro | Valor (outras rendas) | GLOCLIENTE.VALOROUTRARECEITA | numeric(23,8) |
| 6 Profissional | Empresa de trabalho | GLOCLIENTE.LOCALTRABALHO | varchar(50) |
| 6 Profissional | Telefone de trabalho | GLOCLIENTE.TELEFONETRABALHO | varchar(11) |
| 6 Profissional | Profissão | GLOCLIENTE.PROFISSAO | varchar(30) |
| 6 Profissional | Data de admissão | GLOCLIENTE.DATAADMISSAO | datetime |
| 6 Profissional | Renda mensal | GLOCLIENTE.RENDAMENSAL | numeric(23,8) |
| 8 Complemento | Usuário, data e hora de inclusão e de alteração | GLOCLIENTE (auditoria) | só leitura |

Ficam para a **parte 2**: a grade de cartões do Financeiro (GLOCLIENTECARTAO) e as abas 3 Referência, 4 Bem e
imóvel, 5 Pessoal (parentes) / 5 Sócio e SPC. Fica para a **parte 3**: a aba 7 Filial (todas as filiais do cliente,
com o plano contábil). Fora da tela: `BLOQUEADO` e `LIMITECREDITO` (tela de bloqueio e limite de crédito, outra
rotina), `SITUACAOCLIENTESPC` (tela do SPC, parte 2) e `CONTACONTABIL` (manutenção da conta contábil, outra rotina).

### 1.2 Regras

| Id | Regra | Onde no legado |
|---|---|---|
| CL-01 | Cliente novo: Ativo, Aplicar item financeiro padrão marcados; Enviar CND e B2B desmarcados; situação SPC Normal (892). | Cliente() |
| CL-02 | Cliente novo: conceito = parâmetro `ConceitoPadraoClienteNovo` (PAR-10), quando > 0. | Cliente.AmbienteAssimilado |
| CL-03 | Parâmetro `BloquearUsuarioTrocarConceito` (PAR-04) ligado: o campo Conceito fica travado. | FEntidade 16014–16045 |
| CL-04 | Ao gravar pela primeira vez, grava a linha da filial logada (GLOCLIENTEFILIAL) e a linha da empresa logada (GLOCLIENTEEMPRESA). Com `DisponibilizarClienteFilial` (PAR-19) ligado, grava também uma linha para cada outra filial **ativa** da empresa logada. | Cliente.ExecutarPersistir, PersitirClienteFiliais |
| CL-05 | Cliente já gravado sem nenhuma filial é recusado: "Deve ser informado a filial para o cliente cadastrado." | Cliente.Validate |
| CL-06 | Informar a rota de venda preenche a rota de entrega e a de cobrança que estiverem vazias. Informar a rota de cobrança preenche a de venda e a de entrega que estiverem vazias. | ClienteFilial.SetRotaVendaDefault / SetRotaCobrancaDefault |
| CL-07 | A condição de pagamento só aceita disponibilidade Recebimento ou Ambas; uma de Pagamento é recusada com uma mensagem. | FEntidade lookupCCondicao_GetExtraFilter / BizObjectLoaded |
| CL-08 | Projeto só aparece com o parâmetro `UsaProjeto` (PAR-58) ligado. O projeto precisa ser analítico (ValidacaoSinteticoAnalitico). | FEntidade.AtivarTabCliente; ClienteFilial.IdProjetos |
| CL-09 | A aba 8 Complemento só aparece depois que o cliente é gravado; a auditoria é sempre só leitura. | FEntidade.AtivarTabCliente, 16023 |
| CL-10 | Auditoria: na inclusão grava usuário, data e hora de inclusão do cliente, da filial e da empresa; na alteração, só a de alteração do cliente. | OnBeforeExecutarPersistir dos três |
| CL-11 | A categoria do cliente precisa ser analítica: "Categoria deve ser do tipo 'analítico'." | Cliente.IdCategoria (ValidarTipoConta) |
| CL-12 | Excluir o papel Cliente exclui antes as linhas de filial e de empresa. | Cliente.ExecutarExcluir |

### 1.3 Achados no sistema novo

- **Falha:** ao marcar o papel Cliente, o sistema novo grava só a GLOCLIENTE, sem a linha da filial e a da empresa
  (CL-04). No banco de dev, a entidade 10004 está assim (os outros 382 clientes têm as duas linhas). Excluir o
  papel também não apaga as linhas filhas (CL-12).
- **Mapeamento errado:** Empresa de trabalho está com 100 caracteres (o banco tem 50), Telefone de trabalho com 20
  (11), Profissão com 100 (30) e Inscrição produtor rural com 20 (15). Faltam no mapeamento Descritivo e Valor de
  outras rendas, Obrigatório pedido B2B e Tipo frete.
- **Enumerados (Regra 19):** Imóvel e Situação SPC são `enum` com os códigos certos (543 e 891), mas o banco grava
  **0** ("Não informado", registro 0 do GLOTIPOENUMERADO) em 382 clientes no Imóvel e no Dia cobrança, valor que
  o `enum` não tem. Dia cobrança (163) e Tipo frete (18) não têm tratamento.
- **Tipo frete:** a coluna IDTIPOFRETE existe no banco e a tela do legado a usa, mas a classe Cliente da cópia que
  temos não tem a propriedade (versão do legado mais nova que o snapshot, como na Natureza jurídica). Todos os 383
  clientes estão com NULL.
- A tela do sistema novo mostra hoje só o aviso "em migração" na aba Cliente.

### 1.4 Regra 18 (FKs)

| FK | Cadastro no sistema novo |
|---|---|
| Categoria, Conceito, Área de venda, Rota, Portador, Meio de publicidade | ✅ (PX-26..31) |
| Condição de pagamento | ✅ (FCondicaoPagamento) |
| Comissionado | ⛔ PX-32 — exceção aprovada: busca só leitura, sem botão Info |
| Projeto | ⛔ PX-08 — exceção aprovada: busca só leitura, sem botão Info |
| Usuário, filial, empresa | login |

### 1.5 Regra 21 (parâmetros)

PAR-04 `BloquearUsuarioTrocarConceito`, PAR-10 `ConceitoPadraoClienteNovo`, PAR-19 `DisponibilizarClienteFilial` e
PAR-58 `UsaProjeto` passam a ser conferidos, com teste para cada valor. O teto de lacunas desce de 47 para 44: na implementação, o PAR-58 continuou `lacuna` (RV-42), porque também é lido no documento financeiro e no saldo do rateio, ainda não migrados; a parte da Entidade ficou com teste para os dois valores.

## 2. Decisões para aprovação

- **CL-D1 — tela:** a aba Cliente do FEntidade passa a ter o cabeçalho e as sub-abas 1 Informação, 2 Financeiro,
  6 Profissional e 8 Complemento com os campos da tabela 1.1. As sub-abas 3, 4, 5 e 7 e a grade de cartões mostram
  o aviso "em migração" até as partes 2 e 3. Toda FK usa o `Lookup` (Regra 20). A aba Cliente só grava quando o
  papel Cliente está marcado.
- **CL-D2 — onde grava:** o servidor grava os campos do cliente na GLOCLIENTE, os da filial na linha da filial
  logada e os da empresa na linha da empresa logada, numa transação só com a Entidade. Na inclusão do papel, cria
  as linhas de filial e de empresa (CL-04, com PAR-19). Ao excluir o papel, apaga antes as linhas filhas (CL-12).
- **CL-D3 — cliente sem a linha da filial ou da empresa logada:**
  - **Sem a linha da empresa logada:** o servidor cria a linha ao gravar, como o legado (`ClienteEmpresa` é
    instanciado e gravado sempre).
  - **Sem a linha da filial logada, mas com outras filiais:** os campos da filial ficam só para leitura, com o
    aviso "Cliente não disponível nesta filial.", como no legado (sem objeto de filial, a tela não edita). Incluir
    a filial fica para a parte 3.
  - **Sem nenhuma filial** (caso da 10004, gerado pela falha): proponho que o servidor crie a linha da filial
    logada ao gravar, em vez de recusar com a mensagem CL-05 — divergência intencional, registrada. Sem isso, a
    10004 não grava mais até a parte 3.
- **CL-D4 — enumerados (Regra 19):** Imóvel (543), Dia cobrança (163) e Tipo frete (18) passam a ser `int`, com a
  lista vinda do banco; 0 ou vazio é lido como "não informado" e gravado como o banco tem hoje (0 no Imóvel e no
  Dia cobrança, NULL no Tipo frete); o servidor confere que o código é do grupo certo. A Situação SPC fica como
  está (sempre 892 na inclusão) até a parte 2.
- **CL-D5 — Tipo frete:** mapeio a coluna IDTIPOFRETE e mostro o campo, como a tela do legado. Registro um item de
  revisão para conferir com a versão nova do legado. A coluna CONTACONTABIL da GLOCLIENTE (também só do banco, sem
  campo na tela) não é mapeada.
- **CL-D6 — Conceito travado (PAR-04):** com o parâmetro ligado, a tela trava o Conceito. O servidor grava o
  conceito do PAR-10 na inclusão e, na alteração, recusa trocar o conceito gravado com a mensagem nova "O conceito
  do cliente não pode ser alterado (parâmetro Bloquear usuário trocar conceito)." No legado era só a trava da tela.
- **CL-D7 — mensagens novas:** o texto do legado para a condição de pagamento de Pagamento (CL-07) está no arquivo
  de idiomas, que não temos. Proponho "A condição de pagamento informada é de pagamento; informe uma de
  recebimento ou ambas."
- **CL-D8 — troca de comissionado com aprovação:** o legado pede senha de aprovação ao trocar o comissionado de um
  cliente gravado (`ExecutarAprovacaoComissionado`, `UsaTrocarComissionado`). Fica para quando o papel Comissionado
  for migrado (PX-32), registrado como item de revisão; até lá, o campo é só leitura (exceção da Regra 18).
- **CL-D9 — mapeamento:** corrijo os tamanhos para os do banco e acrescento as colunas que faltam (1.3).

## 3. Testes

- Serviço (SQLite): CL-01..CL-12, CL-D3, CL-D4 (código fora do grupo recusado), CL-D6; cada parâmetro com os
  valores possíveis (Regra 21).
- BancoReal (com rollback): colunas e tamanhos de GLOCLIENTE/GLOCLIENTEFILIAL/GLOCLIENTEEMPRESA; os grupos 18, 163
  e 543 no GLOTIPOENUMERADO; incluir o papel Cliente numa entidade e conferir as três linhas.
- Front (Vitest): schema e lógica da aba (rotas CL-06, visibilidade CL-08/CL-09, trava CL-03).
