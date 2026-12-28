# Spec — Parâmetros da Entidade e dos cadastros do MOD-02 (RV-40)

> **Versão:** 1.0 — aprovada pelo usuário em 2026-12-28
> **Data:** 2026-12-28
> **Origem:** Regra 21 — lacunas `RV-40` de `specs/parametros/matriz-parametros.md` (26 parâmetros)
> **Branch:** `feat/mod-02-entidade-parametros`

## 1. Objetivo

Fechar as 26 lacunas do RV-40. Cada parâmetro foi conferido no legado: onde e como é lido, e se é lido no servidor ou
na tela. Também foi conferido no banco: tipo, nível e valor no dev. Para cada um, esta spec decide uma de três coisas:

- **Fazer agora:** o parâmetro age sobre algo que a tela nova já grava. Ganha teste para cada valor possível e fica
  `coberto` na matriz.
- **Junto com a tarefa dona:** o parâmetro age sobre um campo ou uma aba que ainda não é gravada (RV-31..39). Continua
  `lacuna` e passa para o RV dessa tarefa. O parâmetro já fica descrito aqui, para a tarefa não precisar reler o legado.
- **Outro módulo:** o parâmetro está num arquivo do manifesto, mas não pertence à Entidade. Continua `lacuna` e passa
  para um RV novo do módulo dono.

Valores no dev: `DisponibilizaEntidadeEmpresa` = True, `TipoBloqueioCpfCnpjDuplicado` = BloquearSalvar,
`VerificarCpfCnpjCadastrado` = True. Os outros 23 não têm valor gravado.

## 2. Fazer agora (6 parâmetros)

### EP-01 — `TipoBloqueioCpfCnpjDuplicado` (PAR-44, enumerado TipoValidacaoCampo 1159, Sistema)

**Legado** (`Entidade.cs:436-462`, servidor):
- Busca outras entidades com o mesmo CPF ou CNPJ (`GetValidacaoEntidadeDuplicada`):
  - id diferente;
  - mesmo tipo de pessoa;
  - mesmo `FisicaTipoJuridica`;
  - mesma inscrição estadual e mesma inscrição municipal, quando informadas.
- Pula funcionário demitido quando a entidade gravada é funcionário.
- Mensagem: `"{CPF|CNPJ} já informado para a(s) seguinte(s) entidade(s):\r\n\r\n"`, mais uma linha por entidade:
  `"{id} - {nome}  {Ativo|Inativo}  {IE: x}  {IM: y}"`. Na pessoa jurídica, o nome vem com a razão social entre
  parênteses.
- Só barra na **inclusão**:
  - **NaoValidar (1160):** não confere;
  - **Avisar (1161):** grava e mostra o aviso;
  - **BloquearSalvar (1162):** não grava.
- Sem valor gravado (0), o legado não faz nada.

**Sistema novo hoje** (`EntidadeService.cs:338-375`):
- mensagem inventada (`"Já existe uma entidade cadastrada com o CPF x."`);
- compara o texto do parâmetro com diferença de maiúsculas;
- sem valor, **bloqueia** (o legado não faz nada);
- o Avisar só escreve no log;
- não confere tipo de pessoa, IE, IM nem funcionário demitido.

**Fazer:** transcrever a regra do legado. O Avisar volta para a tela pelo mesmo caminho do aviso do CPF (PR #100),
juntando os dois avisos como o legado (`ShowMensagemAvisoEntidade`). Testes: os três valores, sem valor, inclusão e
alteração, PF e PJ, e IE/IM diferentes.

> **DÚVIDA EP-01a:** o filtro "funcionário demitido" lê a situação do funcionário (`VerificarFuncionarioDemitido`).
> Vou conferir a fonte na implementação. Se ela depender de dados da Folha que ainda não foram migrados, o filtro
> fica como porta pendente, registrado no RV-33 (Funcionário).

### EP-02 — `VerificarCpfCnpjCadastrado` (PAR-60, booleano, Sistema)

**Legado** (`EntidadeFisica.cs:111-128` e `198-203`; `EntidadeJuridica.cs:133-150`; `AcessoGlobalFactory.cs:1019`):
quando o parâmetro está ligado e o CPF/CNPJ **muda**, na inclusão ou na alteração:
1. confere os dígitos (`ValidacaoCpfCnpj`, que respeita `AceitaCnpjCpfInvalido`, já coberto);
2. procura outra entidade com o mesmo CPF/CNPJ e o mesmo tipo de pessoa, sem filtro de IE/IM e sem exceção de
   funcionário.

Se achar, **recusa** com a mesma mensagem do EP-01: o setter lança exceção com a mensagem que volta.

**Sistema novo hoje:** não lê o parâmetro.

**Fazer:** com o parâmetro ligado, recusar CPF/CNPJ alterado ou novo que já exista em outra entidade. Testes: ligado e
desligado; inclusão; alteração com CPF igual ao gravado (não confere); alteração com CPF novo duplicado.

### EP-03 — `TipoPessoaPadraoEntidade` (PAR-50, enumerado EntidadeFisicaJuridica, Empresa)

**Legado** (`Entidade.cs:199-204`, servidor, na entidade nova): o tipo de pessoa da entidade nova vem do parâmetro.
Sem valor, a entidade nova é **Física**.

**Sistema novo hoje:** a tela abre sempre como Física, valor fixo.

**Fazer:** o **Novo** da tela lê o parâmetro (`useParametro`) e usa Física quando ele está sem valor. Testes: sem
valor, Física e Jurídica.

### EP-04 — `ClienteConsumidor` (PAR-09, lookup IClienteConsulta, Empresa)

**Legado** (`FEntidade.cs:17396-17407`, tela): a entidade configurada como cliente consumidor **não pode ser
editada**. A tela abre só para consulta. As outras duas leituras (`Cliente.ClienteConsumidor` e
`Entidade.EntidadeExportacao`) são da venda e da nota fiscal (outro módulo).

**Sistema novo hoje:** não lê o parâmetro.

**Fazer:**
- **Tela:** com o id da entidade igual ao parâmetro, abre só para consulta e mostra o aviso
  "Esta entidade é o cliente consumidor (parâmetro) e não pode ser alterada.".
- **Servidor:** recusa a alteração e a exclusão com a mesma mensagem. A trava da tela vira validação no servidor,
  como nas outras telas.

O texto da mensagem é novo, porque no legado era só a tela travada.

Testes: sem valor; com valor e outra entidade; com valor e a própria entidade.

> A parte de `PermiteEditarEntidade` que trava a **filial** pelo perfil (`PerfilEmpresa.Filial`) depende do nível
> Perfil, que o sistema novo ainda não lê. Ela vai para o RV-35 (Filial).

### EP-05 — `DisponibilizarClienteFilial` (PAR-19, booleano, Empresa)

**Legado** (`Cliente.cs:267-291`, servidor): o primeiro registro de um cliente grava o cliente na empresa
(`GLOCLIENTEEMPRESA`) e na filial logada. Com o parâmetro ligado, grava também em todas as outras filiais ativas da
empresa.

**Sistema novo hoje:** ao marcar o papel Cliente, o servidor cria a linha em `GLOCLIENTE`, mas não grava a empresa nem
nenhuma filial. O cliente novo fica sem empresa e sem filial.

**Fazer:** não cabe aqui. Gravar a empresa e as filiais do cliente é a regra do papel Cliente, e a tabela de filial do
cliente ainda precisa ser conferida. Passa para o **RV-31** (Cliente), com prioridade. O RV-31 ganha esta descrição:
"o cliente novo é gravado sem empresa nem filial".

> Este é o único item da seção 2 que não fecha a lacuna. Ele está aqui porque o defeito existe **hoje**, ao marcar
> Cliente numa entidade. Se você preferir, corrijo nesta tarefa, depois de conferir as tabelas.

### EP-06 — `DescontoAcrescimoCondicaoPagto` (PAR-17, booleano, Filial)

**Legado** (`FCondicaoPagamento.cs:1302-1322`, tela): com o parâmetro **desligado**, marcar "Recebe acréscimo" ou
"Recebe desconto" mostra os avisos:
- "Ao MARCAR a opção 'Recebe acréscimo', é aconselhável ser configurado o parâmetro que o\r\ndesconto/acréscimo
  automático é definido pela condição de pagamento."
- o mesmo texto com "Recebe desconto".

**Sistema novo hoje:** a tela de Condição de pagamento não mostra os avisos.

**Fazer:** mostrar os avisos ao gravar, como no legado (`EmitirAviso`), lendo o parâmetro com `useParametroBool`.
Testes: ligado e desligado, com cada marca.

## 3. Junto com a tarefa dona (12 parâmetros)

| PAR | Parâmetro | Nível | Legado | Depende de | Vai para |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PAR-42 | `SexoPadrao` | Filial | `EntidadeFisica.cs:84`: o sexo da pessoa física nova vem do parâmetro | o sexo ainda não é gravado | RV-39 |
| PAR-51 | `TipoValidacaoInscricaoEstadual` | Empresa | `Entidade.cs:341-356`: o contribuinte do ICMS sem IE é aceito, avisado ("é aconselhável…") ou recusado ("deve ser informado…") | `ContribuinteICMS` ainda não é gravado | RV-39 |
| PAR-18 | `DisponibilizaEntidadeEmpresa` | Sistema | `FEntidade.cs:16856`: libera a grade Empresas na alteração; `Entidade.cs:901`: grava a entidade nas outras empresas | a grade Empresas ainda não é gravada | RV-39 |
| PAR-48, 49 | `TipoEspecificoEntidadeFisica/Juridica` | Empresa | `Entidade.cs:605-653`: tipo específico padrão por tipo de pessoa, recusando um tipo de outro tipo de pessoa | campo Tipo específico (ver EP-07) | PX-23 |
| PAR-52, 53, 54 | `TipoValidacaoTipoEspecificoEntidade` (geral, Cliente, Fornecedor) | Empresa | `FEntidade.cs:19288-19338`: tipo específico vazio é aceito, avisado ("É recomendado…") ou recusado ("Deve ser informado o tipo específico da entidade."); Cliente e Fornecedor ativos usam o parâmetro deles quando o geral não recusa | campo Tipo específico (ver EP-07) | PX-23 |
| PAR-10 | `ConceitoPadraoClienteNovo` | **Perfil** | `Cliente.cs:226`: o conceito do cliente novo vem do parâmetro | dados do Cliente e nível Perfil | RV-31 |
| PAR-04 | `BloquearUsuarioTrocarConceito` | **Perfil** | `FEntidade.cs:16021-16038`: trava o campo conceito do cliente | dados do Cliente e nível Perfil | RV-31 |
| PAR-25 | `ObraControlada` | Empresa | `FEntidade.cs:16421-16440`: libera situação e data da situação da obra | dados da Obra | RV-36 |
| PAR-05 | `CalculoComissao` | Filial | `FEntidade.cs:15295`: lido ao abrir a tela, para os campos de comissão | dados do comissionado | RV-37 |

### EP-07 — campo **Tipo específico** da tela (achado)

A tela nova tem um campo **obrigatório** "Tipo Específico" com quatro opções fixas no código (Geral, Produtor Rural,
Órgão Público, MEI). Esse campo não existe assim no legado:
- é a FK `GLOENTIDADE.IDGLOTIPOESPECIFICOENTIDADE` para `GLOTIPOESPECIFICOENTIDADE`, anulável;
- só é obrigatório pelos parâmetros PAR-52..54.

O campo também não é enviado ao servidor. No dev, a tabela está vazia e as 478 entidades estão sem tipo.

**Fazer agora:** tirar o campo da tela até o cadastro existir. Ele bloqueia o usuário com opções inventadas (Regras 18
e 20). Registrar **PX-23**: cadastro do Tipo específico da entidade (`GLOTIPOESPECIFICOENTIDADE`, MOD-02). Quando o
PX-23 for feito, o campo volta como `Lookup`, com os parâmetros PAR-48, 49 e 52..54.

## 4. Outro módulo (8 parâmetros)

| PAR | Parâmetro | Legado | Dono | Vai para |
| :--- | :--- | :--- | :--- | :--- |
| PAR-36..39, 45..47 | `ReceberMedida1..3`, `ReceberVolume`, `TipoDimensaoMedida1..3` | `GlobalUtil.PermiteMedidasDimensaoConfigurada`: medidas e volume configurados para o produto | Estoque/Produto (MOD-03) | **RV-44** (novo) |
| PAR-23 | `IntegracaoPlugin` | `Entidade.OnValidate` (`Entidade.cs:2590`): sincronização com o e-commerce (Meus Pedidos) | integração e-commerce | **RV-45** (novo) |

Os 7 parâmetros de medida estão no manifesto só porque `GlobalUtil.cs` está lá. Eles continuam `lacuna`, com o RV
novo do dono. O teto de lacunas não sobe.

Seções 2, 3 e 4: 6 + 12 + 8 = 26 parâmetros.

## 5. Resultado na matriz e na trava

- `coberto`: PAR-44, PAR-60, PAR-50, PAR-09 e PAR-17 (5), cada um com os testes da seção 2.
- O teto `LacunasTeto` em `ParametrosConferidosTests` desce de **60 para 55**.
- Mudam de RV:
  - PAR-19 vai para o RV-31;
  - os 12 da seção 3 vão para o RV indicado;
  - os 8 da seção 4 vão para o RV-44 e o RV-45.
- **Novos:** PX-23, RV-44 e RV-45. O RV-31 recebe o achado do EP-05.

## 6. Fora do escopo

- Parâmetros de nível **Perfil**: o sistema novo ainda não lê o perfil (DÚVIDA 2026-10-21). PAR-04 e PAR-10 seguem
  com o RV-31.
- Telefones, contatos, CNAEs e endereços: RV-38.

## 7. Testes previstos

| Item | Testes |
| :--- | :--- |
| EP-01 | NaoValidar; Avisar (grava e devolve o aviso); BloquearSalvar (recusa); sem valor (nada); alteração (não barra); PF e PJ; IE/IM diferentes (não é duplicado); texto da mensagem do legado |
| EP-02 | desligado; ligado com CPF novo duplicado (recusa); alteração com CPF igual (não confere); PJ com CNPJ duplicado |
| EP-03 | sem valor (Física); Física; Jurídica |
| EP-04 | sem valor; outra entidade; a própria entidade (tela só consulta; servidor recusa alterar e excluir) |
| EP-06 | ligado (sem aviso); desligado com acréscimo, com desconto e com os dois |
| EP-07 | a tela não tem mais o campo Tipo específico fixo (teste de trava) |
