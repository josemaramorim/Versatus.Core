# SPEC — Regras Anti-Alucinação
## Documento: 03-REGRAS-ANTI-ALUCINACAO.md

> **Versão:** 1.0 | **Data:** 2026-04-27  
> **Finalidade:** Conjunto de regras para garantir que a IA não invente nada durante a migração

---

## 1. O Problema

Modelos de linguagem (IA) tendem a:
- **Completar lacunas** com soluções "razoáveis" que podem não ser o que o sistema faz
- **Melhorar** código sem ser pedido, quebrando comportamentos existentes
- **Renomear** entidades ou colunas para seguir "boas práticas" novas
- **Simplificar** lógica de negócio sem entender o porquê ela é complexa
- **Inventar** campos ou métodos que "fazem sentido" mas não existem no legado

No contexto de migração de um ERP com **anos de produção**, qualquer dessas situações
pode causar bugs silenciosos difíceis de rastrear.

---

## 2. As 10 Regras

### REGRA 1 — Nomes de tabelas são sagrados
**Nunca renomear** nomes de tabelas de banco. O atributo `[TableName]` do Gentle.NET
define o nome real da tabela. No EF Core, esse nome deve ser preservado via `[Table("nome")]`
ou na configuração do modelBuilder.

```
❌ Errado:   modelBuilder.Entity<Cliente>().ToTable("Clientes")  // plural inventado
✅ Correto:  modelBuilder.Entity<Cliente>().ToTable("EntCliente")  // nome real do legado
```

### REGRA 2 — Nomes de colunas são sagrados
As propriedades do Gentle.NET mapeiam diretamente para colunas. Preserve os nomes.
Quando houver dúvida sobre o nome de uma coluna, reporte como `DÚVIDA` e não invente.

### REGRA 3 — Não adicionar campos novos sem autorização
Se a entidade `Cliente` no legado tem 30 campos, a entidade nova tem 30 campos.
Não adicionar `CreatedAt`, `UpdatedAt`, `IsDeleted` ou qualquer outro campo de infraestrutura
sem um pedido explícito e uma SPEC atualizada.

### REGRA 4 — Não remover campos sem autorização
Se um campo existe no legado, ele existe no novo — mesmo que pareça obsoleto.
Marcar campos suspeitos com `// LEGADO: verificar se em uso` mas mantê-los.

### REGRA 5 — Não refatorar regras de negócio
Se `DocumentoVendaSituacao.Confirmar()` tem 200 linhas de lógica complexa,
essa lógica deve ser migrada fielmente. Não "limpar", não "separar responsabilidades",
não "aplicar SOLID" sem aprovação explícita.

**Exceção:** Se a lógica usa API removida do .NET Core (ex: `Thread.Abort`), adaptar APENAS
o mínimo necessário e documentar a mudança na SPEC.

### REGRA 6 — Sequencial de IDs não é IDENTITY
O sistema legado usa `GeradorSequencial` para criar IDs por filial.
**Nunca** substituir por `IDENTITY` ou `GUID` sem entender e replicar o mecanismo legado.
Isso pode quebrar a integridade referencial do banco existente.

### REGRA 7 — Quando em dúvida, PARE e PERGUNTE
Se a SPEC não especifica algo, a IA deve:
1. Parar
2. Reportar o que está indefinido
3. Aguardar instrução

Não deve: inventar, assumir, usar "melhor prática" por conta própria.

### REGRA 7.1 — Alterações na SPEC devem ser solicitadas explicitamente
Se a IA identificar a necessidade de uma mudança ou adição na arquitetura/código que não está na SPEC atual:
1. A IA pode **sugerir** a alteração na SPEC
2. Mas **não deve implementar** a mudança até que a SPEC seja atualizada
3. A alteração na SPEC deve ser feita pelo desenvolvedor (que pode usar a IA para isso se desejar)
4. Só então a implementação pode prosseguir baseada na SPEC atualizada

**Exemplo:**
```
IA: "Para implementar este handler, seria necessário adicionar um campo 'Status' na entidade Produto. Sugiro atualizar a SPEC na seção 4.1 para incluir este campo."
[DESENVOLVEDOR decide se atualiza a SPEC ou não]
[Se atualizar, DESENVOLVEDOR instrui IA a implementar baseado na SPEC atualizada]
```

### REGRA 7.2 — Confirme as tarefas do módulo antes de começar
Antes de iniciar um módulo, revise a SPEC completa do módulo e confirme que todas as tarefas, itens de implementação e dependências estão descritos.
- Se algo estiver faltando, atualize a SPEC primeiro
- Se a SPEC não cobrir o necessário, não execute o trabalho até que ela seja ajustada
- Esse processo deve ser aplicado a todos os módulos, sempre

### REGRA 7.3 — Use Git para versionar SPECs e código
O projeto é controlado por Git. Todas as alterações de SPEC e código devem ser feitas em branches claras e revisadas antes de integrar.

O projeto é controlado por Git. Todas as alterações de SPEC e código devem ser feitas em branches claras e revisadas antes de integrar.

- Crie branches por módulo/tarefa e use nomes descritivos
- Faça commits pequenos e focados, com mensagens que expliquem o porquê da mudança
- Atualize a SPEC antes de implementar o código quando a alteração for necessária
- Commitar a SPEC atualizada primeiro, depois o código que segue a SPEC
- Use Pull Request/Merge Request para revisão e auditoria
- Adote um fluxo com `develop` para integração contínua e `release/*` para estabilização
- Só integre em `main` através de um merge de `release/*` aprovado
- Mantenha `.gitignore` atualizado para arquivos de build, binários e configurações locais

Isso garante que o histórico do Git reflita tanto a evolução da SPEC quanto a implementação do código.

### REGRA 8 — Uma SPEC, um pedido
Nunca pedir à IA "migre tudo isso". Sempre um item de cada vez. Sessões grandes
aumentam a chance de a IA perder o fio condutor e começar a inventar.

### REGRA 9 — Código gerado deve citar sua origem
Todo código gerado pela IA deve incluir um comentário indicando de onde veio:

```csharp
// Origem: servidor/objeto de negócio/acesso.global/Cliente.cs (legado)
// Tabela: EntCliente
public class Cliente { ... }
```

Isso permite rastrear e auditar facilmente.

### REGRA 10 — Testes de paridade antes de desligar o legado
Antes de desligar um módulo legado, executar testes que comparam a saída do novo sistema
com a saída do legado para os mesmos inputs. Só desligar o legado quando a paridade
estiver em 100% nos cenários críticos.

### REGRA 11 — Nunca criar classes `*Lista` — usar coleções nativas do .NET
As classes `[Entidade]Lista` do legado existiam apenas para o .NET Remoting com `ArrayList`
não-genérico. **Não têm equivalente no novo sistema.**

```csharp
// ❌ PROIBIDO — nunca replicar o padrão legado
public class ClienteLista : ListBase { ... }

// ✅ CORRETO — usar coleções nativas
private readonly List<Cliente> _clientes = [];        // interna (mutável)
public IReadOnlyList<Cliente> Clientes => _clientes.AsReadOnly(); // exposta (imutável)

> Em .NET Core use coleções genéricas do .NET em vez do legado. `IList<T>` ou `List<T>` são
> aceitáveis internamente, mas a exposição pública deve preferir `IReadOnlyList<T>`.
> Jamais usar `IList` sem tipo genérico, `ArrayList` ou `ListBase`.
```

**Regra completa:** Ver `decisoes/DEC-005-COLECOES-E-BOAS-PRATICAS.md`

### REGRA 12 — Boas práticas de C# são obrigatórias, não opcionais
Todo código gerado deve seguir as boas práticas definidas em `DEC-005`:
- DTOs e Value Objects como `record`
- Todo I/O `async` com `CancellationToken`
- Injeção via construtor
- `Nullable` habilitado (`<Nullable>enable</Nullable>`)
- Guard clauses no início dos métodos (`ArgumentNullException.ThrowIfNull`)
- Enums com valores inteiros preservados do banco (compatibilidade)
- `ILogger<T>` com log estruturado — sem concatenação de strings
- Exceções da hierarquia `VersatusException`, nunca `Exception` genérica
- Validations esperadas devem retornar `Result`/`ValidationResult`, não usar exceções como controle de fluxo
- Expressões modernas de C# 12 (collection expressions, primary constructors, switch expressions)

### REGRA 13 — Não usar exceções para validação esperada
Validações de entrada e regras de negócio esperadas devem ser retornadas como resultados de validação estruturados.
Exceções devem ser reservadas para falhas inesperadas ou violações de invariantes.

```csharp
// ✅ use retorno estruturado para validação
public record ValidationError(string Campo, string Mensagem);
public record ValidationResult(bool IsValid, IReadOnlyList<ValidationError> Errors);

public async Task<Result<DocumentoResponse>> Handle(DocumentoCommand command, CancellationToken ct)
{
    var validation = _validator.Validate(command);
    if (!validation.IsValid)
        return Result<DocumentoResponse>.Fail(validation.Errors);

    var documento = await _service.CriarDocumentoAsync(command, ct);
    return Result<DocumentoResponse>.Ok(documento);
}
```

> Taxa de exceção alta torna a aplicação lenta e dificulta análise. Use erros estruturados para regras de negócio comuns.

### REGRA 14 — Persistência do Log de Progresso (Handoff)
Toda sessão de trabalho deve **obrigatoriamente** encerrar com a atualização da Seção 5 do `specs/04-CONTRATO-DA-IA.md`.
- A IA deve registrar o que foi feito, qual a branch atual e qual o próximo passo.
- Isso previne que a próxima instância da IA reinicie tarefas já concluídas ou ignore decisões arquiteturais tomadas durante a sessão.

### REGRA 15 — Commits e Branches Atômicos
A IA deve seguir rigorosamente o fluxo de trabalho atômico:
1.  **Uma Tarefa, Uma Branch:** Para cada nova tarefa ou fase da SPEC, uma nova branch deve ser criada a partir de `develop` (ex: `feat/mod-02-repositories`). Nunca trabalhe diretamente em `develop` ou misture tarefas em uma mesma branch.
2.  **Mudança Pequena = Commit Imediato:** Nunca acumule grandes volumes de código alterado sem um commit lógico. Commite ao finalizar cada item de implementação.
3.  **Aprovação para Merge:** Ao concluir o trabalho em uma branch, a IA **DEVE PERGUNTAR** ao usuário se pode realizar o merge para a branch `develop`. Nunca faça merge automático.
4.  **Handoff e Sincronização:** Atualize o `task.md`, `walkthrough.md` e o Log de Progresso no `04-CONTRATO-DA-IA.md` a cada tarefa concluída. Esses arquivos devem ser commitados junto com o código.
5.  **Troca de IA:** Se houver troca de assistente, a nova IA deve ler o último Handoff e verificar a branch atual antes de qualquer ação.

### REGRA 16 — Paridade Estrita de Validações e Parâmetros
Toda regra de validação legada (especialmente aquelas que dependem de parâmetros de configuração do banco de dados, como `CpfCnpjObrigatorio`, `TipoBloqueioCpfCnpjDuplicado` ou `AceitaCnpjCpfInvalido`, ou de regras de localização/país) é considerada **crítica**.
- **PROIBIDO**: Ignorar parâmetros de configuração de validação cadastrados na tabela `GloParametro`.
- **PROIBIDO**: Bypassar validações de formato ou unicidade sem implementar o comportamento condicional herdado (como o bypass de validação para estrangeiros/outros países).
- **MANDATÓRIO**: Lógica de cálculo ou validação de regras fiscais deve ser implementada com rigor matemático de dígitos verificadores e limites de caracteres, pois falhas nessas validações causam cálculos fiscais incorretos e anomalias de faturamento.

### REGRA 17 — Desacoplamento Estrito de Controladores (Clean Architecture)
Os controladores (Controllers) devem atuar puramente como adaptadores de entrega HTTP finos e limpos.
- **PROIBIDO**: Injetar ou acessar o `DbContext` ou qualquer `IRepository` de dentro de qualquer classe de controlador.
- **PROIBIDO**: Instanciar ou montar agregados e entidades de domínio diretamente dentro de controladores.
- **PROIBIDO**: Aninhar classes de DTOs ou Commands dentro de classes de controlador. DTOs de request devem ser declarados como `record`s independentes na camada de Domínio/Aplicação.
- **OBRIGATÓRIO**: Depender exclusivamente de interfaces de **Serviços** (`IService`) e repassar os DTOs/records intactos para a camada de negócios.

### REGRA 18 — Dependências de FK primeiro (o cadastro da FK antes do formulário que a usa)
Uma classe ou formulário que referencia outra tabela por FK só é implementado depois que a classe dessa FK existe por
completo no sistema novo: **entidade + mapping + serviço/endpoint no backend e tela de cadastro no frontend**, conferidos
no legado (`projeto_tag_1906/`). Assim, quando um formulário como o Documento é criado, todas as suas FKs já estão
prontas no backend e no frontend.
- **OBRIGATÓRIO**: ao especificar ou quebrar em tarefas uma entidade ou tela (`/specify`, `/plan`, `/tasks`,
  `spec-generator`), listar todas as FKs dela (`sys.foreign_keys` do banco + o legado) e conferir se cada uma já tem
  backend e tela no sistema novo.
- **OBRIGATÓRIO**: FK sem classe completa vira uma **tarefa anterior** (com spec aprovada) que migra o cadastro da FK
  — mesmo que seja de outro módulo — e entra no `Depende de:` da tarefa que a usa. A ordem topológica do `plan.md` e do
  `tasks.md` inclui esses cadastros.
- **PROIBIDO**: implementar o formulário assumindo que a FK "existe só no banco", ou contornar a falta do cadastro com
  valor fixo, combo sem tela de manutenção ou regra da FK ignorada (ex.: a flag sequencial do tipo de documento).
- **EXCEÇÃO**: só com decisão explícita do usuário, registrada como pendência (`Pendências cross-módulo` do `tasks.md`
  do módulo) com o motivo e a tarefa que vai resolvê-la.
- **Origem**: incidente de 2026-12-27 (MOD-05) — o Documento foi feito antes do cadastro de Tipo de Documento
  (`GLOTIPODOCUMENTO`, MOD-02, PX-02): sem a tela, as regras e os padrões do tipo (como o número sequencial) ficaram de
  fora do formulário.

### REGRA 19 — Tipo enumerado: conferir se o código vem do banco ou de um enum
Todo campo de tipo enumerado é conferido **antes** de ser mapeado ou gravado: o código vem de uma tabela do banco
(`GLOTIPOENUMERADO` e o pai do `[TipoEnumerado(n)]`, ou outra tabela de domínio) ou só de um `enum` do código? Assim
nunca se grava um código de enum errado.
- **OBRIGATÓRIO**: ao especificar a entidade ou a tela, comparar valor a valor o `enum` do sistema novo com o legado
  (`projeto_tag_1906/`) **e** com as linhas do banco (`SELECT IDGLOTIPOENUMERADO, DESCRICAO FROM GLOTIPOENUMERADO WHERE
  IDGLOTIPOENUMERADOPAI = n`), registrando na spec a origem e as diferenças (valor que só existe no banco, só no
  código, ou com número diferente).
- **OBRIGATÓRIO**: quando o banco tem valores que o `enum` não tem (inclusive o `0` "Não informado"), a coluna é
  mapeada como `int` e a lista da tela vem do banco; o servidor confere na gravação que o código existe no banco. Um
  `enum` do código só é usado quando cobre exatamente os valores do banco.
- **OBRIGATÓRIO**: a lista de uma tela nunca é montada a partir de um `enum` do código quando o banco é a fonte; e um
  `enum` novo só é criado transcrevendo os números do legado e conferindo-os contra o banco.
- **PROIBIDO**: gravar um número de enum sem essa conferência, renumerar, "corrigir" ou deduzir valores pela ordem ou
  pela descrição.
- **Origem**: pedido do usuário de 2026-12-28 (E5-T09b0a, Histórico padrão) — o `IDPROCESSO` é FK de
  `GLOTIPOENUMERADO` (pai 129, 64 processos), mas o `enum ProcessoOrigem` do sistema novo tem 62: faltam o 723
  (Projeção de fluxo de caixa, comentado no legado), o 1490 (Referência documento fiscal) e o 0 (Não informado),
  usado por 9 históricos.

### REGRA 20 — Campo de FK: sempre o componente `Lookup`
Todo campo de tela que escolhe um registro de outra tabela (FK) usa o componente `Lookup`
(`src/Versatus.Frontend/src/components/common/Lookup/`), com o tipo registrado no catálogo de lookups. Isso substitui
o `LookupEdit` do legado e faz com que toda FK tenha o mesmo comportamento: digitar o código ou a descrição, botão Info
(ícone ⓘ ou F5) que abre o cadastro da FK por cima da tela atual, e Novo que, ao gravar, volta com o código já
selecionado.
- **OBRIGATÓRIO**: o campo de FK é `<Lookup tipo="..." />`. Se o tipo ainda não existe no catálogo, ele é criado na
  mesma tarefa, apontando para a busca e para a configuração de cadastro da FK.
- **OBRIGATÓRIO**: uma FK sem cadastro no sistema novo entra no catálogo sem cadastro (o botão Info não aparece) e é
  registrada como pendência (lista PX), conforme a Regra 18.
- **PROIBIDO**: `Select`, `Autocomplete` ou campo numérico solto para escolher FK. Listas de enumerado (Regra 19) não
  são FK de cadastro e continuam como `Select` com a lista do banco.
- **Origem**: pedido do usuário de 2026-12-28, ao aprovar o componente (spec `docs/spec_componente_lookup.md`).

---

### REGRA 21 — Parâmetro conferido: nenhum parâmetro do legado é esquecido
Os parâmetros (`GLOPARAMETRO` / `Parametros.X` do legado) mudam o comportamento do sistema por cliente. Todo parâmetro
lido pelo código legado que está sendo migrado é levantado, conferido e testado em todos os valores possíveis.
- **OBRIGATÓRIO**: toda tarefa que migra um arquivo do legado acrescenta o caminho em
  `specs/parametros/manifesto-legado.txt` e roda `python -I scripts/parametros/extrair.py`, que atualiza
  `specs/parametros/inventario.json` com cada `Parametros.X` lido (arquivo:linha).
- **OBRIGATÓRIO**: cada parâmetro do inventário tem uma linha **PAR-xx** em `specs/parametros/matriz-parametros.md`,
  com chave, tipo, nível (Sistema, Empresa, Filial, Perfil), valores possíveis conferidos no banco (`GLOTIPOENUMERADO`,
  Regra 19), valor no dev, onde o legado lê (servidor ou tela) e os testes.
- **OBRIGATÓRIO**: `coberto` só com teste para **cada valor possível** — enumerado: um por valor; booleano: os dois;
  lookup: informado e ausente — e não só para o valor que o banco de dev tem hoje. A regra roda onde o legado a roda.
- **PROIBIDO**: escrever fixa, na tela ou no servidor, uma regra que o legado decide por parâmetro (caso real: CPF
  obrigatório fixo na tela, com `CpfCnpjObrigatorio = NaoValidar` no banco).
- **PROIBIDO**: comparar o valor do parâmetro como texto solto sensível a maiúsculas (caso real: `"True"` no banco,
  `"true"` no código). Leitura pelo repositório de parâmetros do servidor e por `useParametro` na tela.
- **Trava sem desvio**: `ParametrosConferidosTests` (roda no CI) reprova parâmetro sem linha, linha `coberto` com teste
  inexistente, `lacuna` sem RV e total de lacunas diferente do teto `LacunasTeto`. O teto só desce: quem fecha uma
  lacuna baixa o número no mesmo commit. Na máquina com o snapshot do legado, a trava também reextrai e reprova
  inventário desatualizado.
- **Origem**: pedido do usuário de 2026-12-28 ("não podemos perder nenhum parâmetro, isso deve ser rígido"), depois do
  caso do CPF obrigatório da Entidade.

---

### REGRA 22 — Cadastro em grade: conferir antes de fazer tela própria
O componente de cadastro em grade (cadastro dinâmico, `src/Versatus.Frontend/src/components/crud/CadastroDinamico/`,
spec `docs/spec_cadastro_dinamico.md`) monta o cadastro inteiro (lista, Novo, Editar, Excluir, Ativo e formulário) a
partir da lista de campos, como o `MostraForm.CriarCadastroDinamico` do legado. Muitos cadastros do legado cabem nele,
inclusive alguns que têm tela própria.
- **OBRIGATÓRIO**: antes de escrever a spec de qualquer formulário ou cadastro, conferir se ele cabe no cadastro em
  grade: rotina do tipo `CadastroDinamico` (136) no `GLOROTINA`, ou tela própria (`Cadastro`, 79) que só tem campos
  simples (texto, número, data, booleano, enumerado, FK por `Lookup`) e regras de servidor, sem abas, grades filhas ou
  comportamento de tela que o componente não faz.
- **OBRIGATÓRIO**: quando couber, a spec diz isso e **pede a aprovação do usuário** para usar o cadastro em grade em vez
  de uma tela própria, mostrando o que a tela do legado tem e o que o componente faria. Sem aprovação, não se escolhe.
- **OBRIGATÓRIO**: o que o componente ainda não faz e a tela precisa vira pedido de extensão do componente na mesma
  spec (para aprovação), e não uma tela própria escondida.
- **OBRIGATÓRIO — conferência por escrito**: a spec lista, item por item, o que a tela do legado faz (travas de campo,
  campos que se preenchem sozinhos, mensagens e perguntas de tela, botões extras), e diz como cada item fica no
  componente. Nada se perde em silêncio.
- **LIMITE DAS EXTENSÕES**: o componente só ganha uma extensão genérica, que sirva para mais de um cadastro (ex.: travar
  a edição de registro do sistema, que vale para Cidade e Bairro). Se um cadastro precisar de **mais de duas extensões
  só dele**, a recomendação passa a ser tela própria, e a spec diz isso. O componente não vira uma tela cheia de exceções.
- **PROIBIDO**: fazer tela própria para um cadastro que cabe no cadastro em grade sem registrar a conferência na spec.
- **Origem**: pedido do usuário de 2026-12-28, ao discutir o componente (País, Estado e Tipo de logradouro).

---

## 3. Checklist de Revisão de Código Gerado por IA

Antes de aceitar qualquer código gerado pela IA, verificar:

- [ ] Todos os nomes de tabelas batem com o legado?
- [ ] Nenhum campo novo foi adicionado sem estar na SPEC?
- [ ] Nenhum campo do legado foi removido?
- [ ] A lógica de negócio espelha o que estava no legado?
- [ ] O código tem comentários de rastreabilidade (origem)?
- [ ] O gerador de sequencial foi respeitado (sem IDENTITY)?
- [ ] Todo enumerado foi conferido contra o legado e o banco, e o código gravado existe no banco (Regra 19)?
- [ ] Todo campo de FK usa o componente `Lookup`, com o tipo no catálogo (Regra 20)?
- [ ] Todo parâmetro lido pelo legado migrado está no inventário e na matriz PAR, com teste para cada valor, e `ParametrosConferidosTests` passa (Regra 21)?
- [ ] A spec conferiu se o cadastro cabe no cadastro em grade e, se cabe, o usuário aprovou usar ou não (Regra 22)?
- [ ] A convenção de nomenclatura do legado foi mantida?
- [ ] Fluxo de validação usa `Result<T>` / `ValidationResult`, não exceções para erros esperados?
- [ ] Exceções são usadas somente para falhas inesperadas/invariantes?
- [ ] Não há "melhorias" não solicitadas?
- [ ] **Não existe nenhuma classe `*Lista` criada?** (usar `IReadOnlyList<T>`)
- [ ] **Coleções de agregado são `List<T>` privada + `IReadOnlyList<T>` público?**
- [ ] **DTOs e Value Objects são `record`?**
- [ ] **Métodos de I/O são `async` com `CancellationToken`?**
- [ ] **Não há `.Result` ou `.Wait()` em cima de métodos async?**
- [ ] **Enums foram usados no lugar de constantes inteiras?**
- [ ] **`ILogger<T>` com log estruturado (sem concatenação)?**
- [ ] **Exceções são da hierarquia `VersatusException`?**
- [ ] **Alterações sugeridas pela IA foram implementadas APENAS após atualização da SPEC?**
- [ ] **Validações críticas e seus parâmetros de banco associados foram respeitados (REGRA 16)?**
- [ ] **O Log de Progresso (Handoff) na Seção 5 do Contrato da IA foi atualizado?**

---

## 4. Como Reportar Problemas Detectados

Quando a IA alucinação for detectada, documente no arquivo `decisoes/ALUCINACOES-DETECTADAS.md`:

```markdown
## [DATA] — [Módulo] — [Descrição]

**O que a IA fez:** ...
**O que deveria ter feito:** ...
**Como foi corrigido:** ...
**Regra violada:** REGRA X
```

Este registro ajuda a calibrar os prompts futuros.

---

## 5. Prompt Padrão de Segurança (copie sempre)

```
=== MODO SPEC-FIRST VERSATUS ===
Projeto: Migração Versatus .NET Framework → .NET Core 8
Regras obrigatórias:
- Implemente EXATAMENTE o que está na SPEC indicada
- Preserve nomes de tabelas e colunas do legado
- Não adicione nem remova campos sem autorização
- Não refatore lógica de negócio
- Se houver dúvida, escreva "DÚPVIDA: [descrição]" e pare
- Cite a origem legada de cada classe gerada nos comentários
- Não use IDENTITY — o sistema usa sequencial customizado
- Se precisar de mudança na SPEC, sugira primeiro — não implemente até a SPEC ser atualizada

BOAS PRÁTICAS OBRIGATÓRIAS (DEC-005):
- NUNCA criar classe [Entidade]Lista — usar IReadOnlyList<T>
- Coleção interna de agregado: List<T> privado + IReadOnlyList<T> público
- NUNCA usar ArrayList — sempre coleções genéricas tipadas
- Todos os métodos de I/O devem ser async com CancellationToken
- DTOs e Value Objects devem ser records
- Nullable Reference Types habilitado (<Nullable>enable</Nullable>)
- Guard clauses no início dos métodos (ArgumentNullException.ThrowIfNull)
- Enums para situações/tipos (preservar valores inteiros do banco)
- ILogger<T> com log estruturado — NUNCA concatenar strings no log
- Exceções da hierarquia VersatusException — NUNCA Exception genérica
- Usar expressões modernas C# 12 (records, switch expressions, collection expressions)
=== FIM DAS REGRAS ===

SPEC de referência: [cole o conteúdo da seção relevante aqui]

PEDIDO: [descreva o que quer que seja implementado]
```

---

## 6. Glossário de Termos do Legado

Para evitar que a IA (ou você) se confunda, aqui estão os termos do legado e seus significados:

| Termo Legado | Significado | Equivalente Novo |
|---|---|---|
| `Ambiente` / `IAmbiente` | Contexto de execução (usuário, filial, transação) | `IContexto` injetado via DI |
| `ObjectBase` | Classe base de todos os objetos de negócio | **Removida** (era para Remoting) |
| `ListBase` | Coleção tipada de objetos de negócio | **Removida** — usar `IReadOnlyList<T>` |
| `[Entidade]Lista` | Classe de coleção no padrão legado | **Eliminada** — sem equivalente |
| `ArrayList` | Coleção não-genérica do legado | **Proibida** — usar `List<T>` |
| `[TableName]` | Atributo ORM Gentle — nome da tabela | `[Table]` do EF Core |
| `Transacao` | Gerenciador de transação do banco | `IDbContextTransaction` |
| `Situacao` | Classe que executa operações de estado no documento | Handler / UseCase |
| `Distribuicao` | Classe base para documentos com distribuição por filial | `DocumentoBase` com IdDistribuicao |
| `AutoSequencial` | Atributo de geração de ID por filial | `GeradorSequencialService` |
| `Gentle.Framework` | ORM legado | Entity Framework Core |
| `MarshalByRefObject` | Habilitador do .NET Remoting | **Removido** totalmente |
| `IAmbiente.Assimilar` | Propagar contexto filho→pai | **Removido** — DI cuida disso |
| `Lookup` | Busca rápida cacheada | `IMemoryCache` ou repositório com cache |
| `DataPatch` | Script de migração de dados em formato legado | Migration do EF Core |

---

*Documento criado em: 2026-04-27*
