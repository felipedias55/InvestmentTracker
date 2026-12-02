# Finanças pessoais — planejamento consolidado

Decisões consolidadas em **06/11/2026**. Status: **somente planejamento**. Este documento não representa implementação, criação de projetos, alteração do banco ou autorização para executar todas as fases automaticamente. Substitui, para este tema, a indefinição do registro inicial em [revisão de cadastros e gastos](revisao-cadastros-e-gastos.md).

Atualização de **15/11/2026**. Cartões de crédito entram na primeira entrega. Cada cartão tem sua moeda (BRL ou USD), e a sua fatura define o horizonte da projeção individual. Correções manuais de registros realizados ficam livres nesta fase.

## 1. Objetivo principal

Saber quanto se gasta por mês, em quê se gasta e quais compromissos ainda precisam ser pagos. O usuário quer avaliar pessoalmente quais gastos fazem sentido e quanto pode destinar a investimentos sem precisar resgatar dinheiro posteriormente para pagar contas.

Houve meses em que uma estimativa incorreta levou ao uso de recursos de investimentos, especialmente cofrinhos com liquidez, para cobrir despesas. O módulo deve tornar esse risco visível antes da decisão, sem decidir pelo usuário ou movimentar investimentos automaticamente.

As análises e decisões serão feitas pelo usuário. Não haverá integração financeira inicial com a carteira, chatbot decisor ou execução automática de aportes.

## 2. Organização e execução definidas

- Manter **o mesmo repositório e a mesma solution** do InvestmentTracker.
- Criar Finanças pessoais como **módulo separado, com projetos `.csproj` próprios**, dentro dessa solution. Esses projetos serão bibliotecas, não servidores adicionais.
- Continuar iniciando **uma única aplicação backend: `InvestmentTracker.Api`**, pelo Visual Studio.
- Manter **um único frontend Angular**, iniciado pelo `ng serve`, com uma área própria de Finanças pessoais.
- Não exigir outro Visual Studio, segunda API ou segunda aplicação Angular em execução.
- Nomes e quantidade exata dos projetos serão definidos no desenho técnico; não estão decididos neste documento.

Direção: monólito modular, separado nas regras e nos dados e compartilhado na execução. Uma nova solution ou aplicação independente não será criada nesta primeira versão.

## 3. Limites entre os módulos

Finanças pessoais terá contas, cartões, lançamentos, categorias de gasto, compromissos e orçamentos próprios. Não reutilizar entidades de investimento só porque ambas envolvem valores monetários.

Compartilhamento permitido quando fizer sentido: navegação, componentes visuais, formatação, mecanismos de ajuda e infraestrutura técnica. Compartilhar a interface não significa unificar saldos ou significados financeiros.

Inicialmente:

- Uma despesa não cria retirada na carteira, reduz patrimônio externo ou modifica posições.
- Uma receita pessoal não cria aporte nos investimentos.
- Movimentações pessoais não alteram dashboard de investimentos, metas, rentabilidade, fluxos ou fotografias.
- Uma destinação para investimentos registrada aqui não executa uma compra nem registra um aporte no outro módulo.
- Um módulo não altera diretamente as tabelas do outro; comunicação futura deverá usar contratos explícitos.
- Investimentos deve continuar funcionando independentemente do uso do módulo pessoal.

Pode ser usado o mesmo banco, mantendo tabelas e persistência próprias. A organização física definitiva — schemas, DbContexts, migrations e compartilhamento da infraestrutura — ainda depende do desenho técnico. Não presumir compartilhamento de entidades ou acesso cruzado por usar o mesmo banco.

## 4. Identidade visual própria

**Decisão explícita do usuário:** embora compartilhe o Angular, Finanças pessoais terá **coloração diferente** da área de investimentos, deixando clara a separação entre os contextos.

Aplicar uma identidade cromática contextual, por exemplo em acentos, cabeçalhos, navegação e seleção de área, mantendo o padrão de componentes, tipografia e interação do projeto. A paleta exata ainda será escolhida; não foi aprovada nenhuma cor específica.

Requisitos:

- Compatibilidade com temas claro, escuro e sistema existentes.
- Identificação textual persistente de qual área está aberta; não depender somente da cor.
- Ao trocar de área, aplicar o tema contextual sem deixar estilos vazarem para a outra.
- Preservar significados de erro, aviso, sucesso e entrada/saída; cores da identidade não podem confundir esses estados.
- Manter privacidade dos valores, legibilidade, foco, comportamento móvel e componentes compartilhados.

## 5. Mecanismos comuns, sem duplicar funcionalidades

Casos semelhantes compartilharão mecanismos parametrizados, com formulários e nomes adequados ao uso:

| Mecanismo | Aplicações | Parâmetros relevantes |
| --- | --- | --- |
| Lançamento avulso | Compra única, receita eventual, Pix recebido, presente/doação | Direção, valor, conta, categoria, datas e situação |
| Recorrência | Assinatura mensal, anual ou outra despesa periódica | Frequência, intervalo, início, término, vencimento, pausa/cancelamento |
| Sequência limitada | Compra parcelada | Valor total, número de parcelas, primeira cobrança, parcela atual e término |
| Alteração com vigência | Aumento/redução de assinatura ou outro compromisso | Novo valor, vigência e alcance da alteração |
| Realização e correção | Pagamento, recebimento, pagamento parcial, estorno e reembolso | Valor/data efetivos, saldo pendente e vínculo com o registro original |

Conceito orientador: uma definição do compromisso origina ocorrências previstas; cada ocorrência registra sua realização. Calendário, relatórios e projeções usam a mesma base, evitando cálculos paralelos por tipo de despesa.

Não unificar comportamentos distintos à força: parcelas precisam fechar um valor total e terminar; uma recorrência pode não ter término; transferências não são renda/gasto; pagamento de fatura não duplica a compra.

### Entradas: decisão da primeira versão

**Entradas serão registradas manualmente**, pelo valor efetivamente recebido. Isso inclui salário líquido, horas extras, pagamentos recebidos, Pix, presentes e doações. Não calcular salário bruto/líquido, benefícios, descontos, reajustes ou verbas de demissão.

A hipótese anterior de salário recorrente automático não faz parte do escopo inicial. Uma nova entrada não altera as seguintes. A projeção não presume que o próximo salário ou outro recebimento chegará antes de ser registrado.

Pix é meio de movimentação, não necessariamente categoria/origem da renda. Permitir descrever a natureza do recebimento sem obrigar categorias excessivas.

### Despesas recorrentes e reajustes

Suportar mensal, anual e intervalos parametrizados. Uma alteração deve indicar se vale somente para uma ocorrência ou para esta e as próximas, com vigência clara.

Aumento, redução, pausa e cancelamento afetam o futuro conforme sua vigência, sem reescrever cobranças realizadas. Exemplo: assinatura de R$ 30 que passa a R$ 40 em julho mantém os pagamentos anteriores com R$ 30. Definir regra explícita para ocorrências futuras já geradas ou editadas individualmente antes de aplicar alterações em lote.

### Compras avulsas e parceladas

Compra avulsa gera uma única despesa. Parcelamento identifica cada ocorrência como parcela X de Y e termina na última. A soma das parcelas precisa coincidir com o total; diferenças de centavos devem ser distribuídas por regra determinística e apresentada ao usuário.

## 6. Histórico, datas e situações

Separar previsto de realizado. Valor, vencimento e data efetiva podem diferir. Prever pendente, parcialmente realizado, realizado e cancelado, com tratamento de atraso derivado das datas/saldo pendente.

- Distinguir competência, vencimento e data efetiva de pagamento/recebimento.
- Ao realizar um compromisso, atualizar sua realização; não criar outra despesa independente para o mesmo pagamento.
- Permitir correções manuais de registros realizados, inclusive valor, data e categoria, com recálculo dos totais, saldos e faturas afetados. Revisões imutáveis, trilha detalhada e motivo obrigatório podem ser avaliados depois. Reajustar uma recorrência continua sem alterar automaticamente ocorrências passadas.
- Estorno/reembolso não apaga o gasto original e precisa refletir corretamente o dinheiro devolvido.
- Compromissos vencidos não desaparecem ao mudar o mês; pagamentos parciais mantêm o restante pendente.
- Definir regras para dia 29/30/31 em meses menores e para fins de semana/feriados. Datas efetivas sempre refletem o que ocorreu, sem deslocamento silencioso.

## 7. Contas, cartões e recursos disponíveis

O saldo precisa ser controlado **por origem**, não apenas somado em um total utilizável.

| Instrumento | Tratamento |
| --- | --- |
| Conta, carteira ou cartão pré-pago | Saldo próprio disponível, com saldo inicial e data de início |
| Cartão de débito | Meio de pagamento vinculado à conta; não cria um segundo saldo do mesmo dinheiro |
| Cartão de crédito | Limite, fechamento, vencimento e faturas; limite não é dinheiro disponível para investir |
| Cartão de benefício | Um ou mais saldos separados, por exemplo alimentação e refeição. Cada saldo tem finalidade e aceitação restritas, registradas pelo usuário. |

Identificar cada cartão com apelido e, opcionalmente, emissor e bandeira. Permitir distinguir cartões do mesmo emissor pelo apelido. Número do cartão (inclusive últimos dígitos), CVV, PIN, validade e credenciais ficam fora do cadastro inicial. Registrar crédito, débito, pré-pago ou benefício, moeda BRL/USD e os vínculos de conta aplicáveis. Para benefício, registrar créditos e gastos por saldo de finalidade. O usuário escolhe qual saldo usar e o sistema controla sua disponibilidade. Regras de aceitação por estabelecimento ficam para avaliação futura. Disponibilidade de benefício aparece separada do caixa livre para pagar faturas ou investir.

### Proposta inicial para faturas

Cadastrar dia de fechamento, dia de vencimento e conta de pagamento padrão por cartão. Atribuir cada compra a uma fatura pelo dia da compra e pela data de fechamento. Como convenção inicial, uma compra na data de fechamento entra na fatura seguinte. Mostrar a fatura sugerida e permitir corrigir manualmente quando o emissor atribuir a compra a outro ciclo.

O vencimento ocorre na primeira ocorrência do dia configurado após o fechamento. Em meses curtos, usar o último dia do mês. Começar com datas de calendário e permitir ajustar fechamento ou vencimento de uma fatura específica, inclusive por fim de semana ou feriado. Usar a data efetiva ao registrar o pagamento. Parcelas entram em faturas mensais consecutivas a partir da primeira selecionada.

Pagar a fatura reduz o saldo da conta de pagamento. O gasto já está representado pelas compras e parcelas, e apenas o saldo pendente da fatura entra na projeção de caixa. Antecipação de parcelas e regras automáticas por emissor podem evoluir depois. Guardar datas por fatura para que mudar o padrão do cartão afete a geração futura.

Manter totais em BRL e USD separados. Para quitar uma fatura em USD com conta em BRL, a proposta inicial é registrar a quantia quitada em USD e o valor efetivamente debitado em BRL. Antes da quitação, exigir um equivalente manual para projetar naquela conta ou sinalizar projeção incompleta. Cálculos usam os valores registrados, com a moeda da fatura preservada.

Cada despesa e fatura deve indicar a conta de pagamento, quando conhecida. Compromissos sem origem definida precisam ficar visíveis como pendência: não podem ser considerados automaticamente cobertos por qualquer conta.

Transferências entre contas próprias alteram origem e destino sem gerar receita/despesa. Não presumir transferências só porque o consolidado tem dinheiro suficiente. Realocar dinheiro não cria disponibilidade adicional nem elimina reservas e obrigações já assumidas.

Incluir conferência com o saldo real e correções rastreáveis, distinguindo ajuste, renda e despesa. O saldo inicial precisa de data para não representar movimentações anteriores como receitas do período.

## 8. Tipos de saída e categorias

Separar **destino/natureza do dinheiro** de **categoria de consumo**:

- Despesa de consumo: moradia, alimentação, transporte, assinaturas etc.
- Destinação para investimentos: reduz o dinheiro disponível nas contas pessoais, sem contar como consumo e sem integração inicial com a carteira.
- Transferência entre contas próprias: não é receita nem despesa no consolidado.
- Ajustes, estornos e reembolsos: tratamento próprio e rastreável, sem mascarar renda/gasto recorrente.

Recorrente, avulso e parcelado são características do compromisso, não substitutos das categorias de gasto. Evitar somar transferências, compras e quitação de fatura como se fossem despesas diferentes.

O usuário pode cadastrar e escolher suas próprias categorias. Cada gasto tem categoria e meio de pagamento independentes. Seguro do carro e IPVA podem ficar na categoria **Carro**, mesmo sendo pagos por cartões ou contas diferentes. No cadastro, distinguir gasto avulso, parcelado e recorrente. Para recorrência, registrar periodicidade, intervalo e eventual término. Uma assinatura anual repete a cada 12 meses, enquanto uma compra parcelada termina na última parcela.

Um resgate de investimento usado para cobrir despesas poderá ser informado manualmente como origem extraordinária de recursos, separado da renda recorrente. Não haverá lançamento automático no módulo de investimentos. A apresentação deve evidenciar quando o mês dependeu desse recurso.

## 9. Calendário e totais

**Requisito confirmado:** visão de calendário para localizar exatamente as cobranças, com totais do dia, mês e ano.

Duas perspectivas complementares:

1. Agenda prevista: vencimentos, parcelas, cobranças recorrentes, compromissos pendentes e atrasados. Não incluir salário futuro presumido.
2. Realizado: datas e valores efetivos de pagamentos e recebimentos.

Ao selecionar um dia, exibir seus lançamentos e totais. Separar receitas, despesas, destinações para investimentos e transferências, bem como previsto, realizado e pendente; não somar estados do mesmo compromisso como gastos adicionais.

Distinguir “gasto por competência” de “saída de dinheiro por data de pagamento”. Por exemplo, uma compra hoje com fatura no mês seguinte afeta essas visões de formas diferentes. A tela deve informar o critério do total exibido.

Permitir análise por conta/cartão e consolidada, com navegação mensal/anual e compreensão de compromissos futuros. A disposição exata das visões será definida no desenho de UI.

## 10. Orçamento, reservas e análise pessoal

Comparar orçamento por categoria com o realizado e manter a parcela ainda necessária para despesas variáveis, como alimentação e transporte. Considerar despesas futuras, não apenas as já pagas.

Prever reserva para despesas anuais e uma margem de segurança definida pelo usuário. Reservar dinheiro não é gerar uma nova despesa: o pagamento correspondente não pode ser descontado duas vezes.

### Saldo mínimo e fontes variáveis

Proposta de regra: configurar um saldo mínimo de segurança por conta de pagamento, na moeda da conta, e um orçamento separado para pequenos gastos variáveis ainda não lançados. Exemplo sintético: com R$ 5.000 disponíveis, piso de R$ 500 e R$ 200 para pequenos gastos, o teto estimado é R$ 4.300 antes dos demais compromissos. Ao registrar um pequeno gasto, reduzir a parcela de orçamento ainda necessária para aquela categoria, além de refletir o pagamento no saldo.

Contas ou cartões pré-pagos abastecidos por transferências têm disponibilidade calculada pelo saldo e pelos movimentos registrados. Uma transferência recebida aumenta o saldo de destino e reduz o de origem, mantendo a renda consolidada. Se a transferência ainda for hipotética, pode ser testada no cenário, com verificação da origem no dia programado. No crédito, separar limite do cartão, orçamento de compras e disponibilidade da conta que paga a fatura. Nos cartões de benefício, considerar cada saldo restrito separadamente.

### Conferência e estimativas aceitas

- Comparar o total calculado da fatura com o total oficial informado pelo usuário e destacar a diferença para revisão.
- Exibir o saldo de faturas atrasadas e parcialmente pagas. Registrar juros e encargos manualmente. Se houver parcelamento da fatura, vincular o saldo financiado ao novo compromisso para que o mesmo principal apareça uma vez na projeção.
- Permitir compromissos com valor estimado, distingui-los dos confirmados e atualizar a mesma ocorrência quando o valor real for conhecido.

Análises pretendidas: gastos por categoria, maiores despesas, evolução mensal/anual, compromissos e diferença em relação ao orçamento. Classificações opcionais como essencial, discricionário ou “quero revisar” são possibilidades de apoio, não julgamento automático do sistema nem campos obrigatórios já aprovados.

O usuário avaliará quais gastos fazem sentido. Não gerar recomendações de compra/venda, cortes obrigatórios ou decisões financeiras automáticas.

## 11. Simulação de uma destinação para investimentos

Antes de registrar a saída, escolher sua **conta de origem** e verificar:

1. A origem possui saldo para aquela saída?
2. Depois dela, conseguirá cobrir seus compromissos nas datas previstas?
3. O planejamento consolidado preservará compromissos, orçamento variável, reservas e margem de segurança?

Exemplo: conta A tem R$ 500, conta B tem R$ 1.000. Destinar R$ 800 a partir da conta A não é possível apenas porque existem R$ 1.500 no total. É necessário reduzir a saída ou registrar uma transferência real antes.

O conceito do cálculo é:

**Recursos disponíveis − compromissos pendentes − orçamento variável ainda necessário − reservas − margem de segurança = disponibilidade estimada antes de investir.**

O cálculo exige alocação sem sobreposição. Despesas pagas já estão refletidas no saldo, e o orçamento considera o restante ainda necessário. Na projeção de cada cartão, a data de referência é o vencimento da fatura selecionada, com a próxima fatura como padrão proposto. Se duas faturas usam a mesma conta, cada projeção também considera os demais compromissos daquela conta com vencimento até a sua data de referência.

Avaliar a projeção **por conta e por data**, inclusive o menor saldo previsto no período, além do consolidado. Um mês pode terminar positivo e ainda faltar dinheiro antes de uma cobrança. Verificar compromissos anuais e parcelas futuras pertinentes, sem dar a entender que uma sobra mensal é livre de todas as obrigações futuras.

Avisos propostos:

- Saldo insuficiente na origem.
- Saída compromete a margem de segurança.
- Saída deixará recursos insuficientes para compromissos registrados, indicando quando/quanto.
- Projeção incompleta por compromisso sem conta ou informação necessária.

Alertas de planejamento inicialmente orientam a decisão, sem bloqueio obrigatório de orçamento. Isso não equivale a autorizar saldo negativo: a regra de validação de saldo/cheque especial ainda será definida. Não consumir automaticamente recursos de outras contas ou investimentos para aprovar a saída.

A projeção inicial usa dinheiro já registrado, sem assumir entradas futuras. Mostrar essa condição, o horizonte e a completude dos dados. O resultado é estimativa baseada nos registros, não garantia de que todas as despesas foram informadas.

### Revisão e consulta dos lançamentos

Incluir estabelecimento e observação como campos opcionais, busca e filtros no histórico, totais do recorte por moeda e acesso aos lançamentos a partir do resumo por categoria. Permitir marcar um gasto **Para revisar** e arquivar contas, cartões e categorias, preservando sua identificação no histórico e retirando-os das opções de novos lançamentos.

Como incrementos, prever copiar um lançamento para um novo formulário com revisão antes de salvar e dividir uma cobrança entre categorias. No rateio, a soma das categorias deve fechar o valor da compra, que aparece uma vez na fatura. Detalhar edição e estorno antes de implementar o rateio.

### Compras planejadas

Nome provisório da área: **Compras planejadas**. Proponho **Lista de reposição** para itens que voltam periodicamente e **Compras em avaliação** para decisões pontuais, como trocar de computador. Em ambos os casos, a categoria responde onde o gasto entraria no orçamento. A finalidade explica por que comprar, por exemplo reposição, trabalho ou lazer. A prioridade pode ser indicada pelo usuário como essencial, adiável ou opcional.

O item pode entrar na lista apenas com um nome. Categoria, finalidade, prioridade, quantidade, unidade, frequência, prazo, preço estimado e reserva são opcionais. Histórico de preços, vínculo com um gasto e simulação podem ser acrescentados quando úteis. No controle de gastos, a finalidade também é opcional.

Os dois tipos podem usar o mesmo item planejado, com frequência opcional e filtros para reposições e compras em avaliação. O item pode ter uma imagem de referência opcional, escolhida pelo usuário, para identificar a versão ou embalagem desejada mesmo quando a marca não é conhecida. Proposta inicial: uma imagem por item, substituível ou removível, aproveitando a seleção, o recorte e a miniatura do cadastro de ativos. A imagem pertence ao item de Finanças pessoais e pode ser exibida na lista e nos detalhes.

- **Lista de reposição:** cadastrar item, quantidade e unidade, data ou frequência esperada e preço estimado opcional. Ao comprar, associar o item à despesa registrada, por exemplo uma cobrança de supermercado com vários itens. Guardar valor, quantidade e data das compras efetivas para comparar preço por unidade em condições equivalentes. A comparação pode começar pelo último preço pago, mostrando a diferença em valor e percentual. Atualizar a estimativa para compras futuras preserva os preços anteriores.
- **Compras em avaliação:** registrar objetivo, prazo desejado opcional e estimativa editável. Comparar comprar agora ou em outra data, à vista ou parcelado, usando o simulador. A comparação futura usa compromissos e saldos conhecidos e sinaliza períodos com informações insuficientes.
- **Valor desconhecido:** permitir deixar o preço em branco. Se houver compra anterior, oferecer o último preço como sugestão datada. Exibir itens sem estimativa como custo ainda desconhecido na projeção quando fizerem parte do planejamento.
- **Reserva e realização:** propor inclusão explícita no orçamento. Itens de reposição já cobertos pelo orçamento da categoria detalham aquele valor. Uma compra em avaliação pode receber uma reserva própria quando o usuário decidir separar dinheiro. Ao registrar a compra, usar a mesma despesa para realizar o planejamento e atualizar a reserva correspondente. O planejamento por si só mantém a compra como intenção.

## 12. Simulações para decisões específicas

Proposta de ferramenta sob demanda para comparar compra à vista e parcelada. Usar as mesmas regras de calendário, faturas, limites e saldos por conta aplicadas ao cadastro. Mostrar custo total, cobranças afetadas, primeiro aperto, impacto na margem e dados faltantes. O cenário é temporário e a confirmação de um lançamento ocorre no fluxo de cadastro.

Financiamento de carro ou apartamento fica como evolução futura do simulador. A primeira versão pode usar uma proposta informada pelo usuário: entrada, valor financiado, prazo, taxa e encargos conhecidos. Mostrar parcelas estimadas, total desembolsado e impacto da entrada e dos pagamentos no orçamento. Começar com uma parcela informada ou um modelo fixo simples e evoluir para cronogramas de amortização distintos quando necessário. Custos de aquisição e manutenção podem ser lançados no cenário como despesas separadas. Simulações de longo prazo que usem hipóteses de renda devem distinguir essas hipóteses das entradas realizadas do módulo. Deixar explícito quais custos e reajustes foram considerados.

## 13. Crescimento e integração futura

O módulo deve poder crescer, integrar-se ou ser extraído sem que essa mudança seja obrigatória agora. Preservar contratos, IDs, responsabilidade pelos dados e histórico.

Uma integração futura poderá relacionar uma destinação pessoal ao aporte efetivo nos investimentos, evitando duplicidade e distinguindo destinação, transferência e compra. Não criar esse vínculo automaticamente na primeira versão.

Separar depois é mais viável com módulos independentes; ainda exigirá trabalho de API/comunicação, dados, configuração, execução e tratamento de falhas. Integrar aplicações separadas também exigiria esses contratos. Compartilhar entidades/tabelas sem limites torna ambas as mudanças mais difíceis. A estrutura escolhida preserva opções, sem prometer extração sem custo.

## 14. Relação com outros planos

- [Android para uso pessoal](plano-android.md): projeto futuro, com início após a conclusão do controle de gastos. Continuidade com a mesma API e base compartilhada entre computador e celular.

- [Melhorias técnicas](plano-melhorias-tecnicas.md): o desenho modular e a preservação dos contratos devem orientar o desenvolvimento.
- [Tutorial guiado](plano-tutorial-guiado.md): pode explicar este módulo futuramente; não é requisito para que os cálculos funcionem.
- [Chatbot](plano-chatbot.md): iniciativa distinta e opcional; não decide orçamento nem movimenta dinheiro. O tutorial continua priorizado antes do chatbot.

Não reintroduzir ideias, teses ou diário de investimentos, retirados anteriormente dos planos.

## 15. Proposta de arquitetura e persistência

Seguir o padrão do projeto atual, com nomes em inglês e bibliotecas na mesma solution. A proposta é usar `InvestmentTracker.PersonalFinance.Domain`, `InvestmentTracker.PersonalFinance.Application` e `InvestmentTracker.PersonalFinance.Infrastructure`, com as mesmas direções de dependência das camadas existentes. A API atual registra o módulo e hospeda suas rotas, e o Angular carrega a área própria sob demanda.

Usar o SQL Server já adotado pelo projeto, com schema `PersonalFinance`, `PersonalFinanceDbContext` e migrations próprias. Manter configurações EF Core na infraestrutura do módulo. Guardar a moeda de cada valor financeiro, usar decimal para dinheiro e datas de calendário para vencimentos. A proposta mantém os modelos de persistência dos módulos independentes, com referências internas por IDs.

Modelo inicial sugerido:

| Entidade | Responsabilidade |
| --- | --- |
| `Account`, `Card`, `BenefitBalance` | Guardar saldo inicial por conta ou finalidade, identificar instrumento, moeda e configurações de cobrança. |
| `ExpenseCategory`, `Expense`, `ExpenseSchedule` | Categoria livre, gasto e regras de geração avulsa, parcelada ou recorrente. |
| `CreditCardStatement`, `StatementPayment` | Ciclo, data de vencimento, valor pendente e pagamento da fatura com sua conta de origem. |

Começar pela jornada de ponta a ponta com conta, cartão, categorias livres, despesas, fatura, calendário e projeção até o vencimento. Incluir avulsas, parcelas e periodicidade nos critérios da primeira entrega. Entradas seguem manuais. Reusar os mecanismos de ocorrência e realização descritos neste documento. Validar o desenho de orçamentos e reservas em seguida, usando os compromissos do mesmo calendário.

## 16. Pontos ainda a detalhar

- Confirmar os nomes propostos e a organização de persistência/migrations após revisar os vínculos entre as entidades.
- Paleta de cores e navegação entre áreas.
- Confirmar o fluxo de fechamento proposto, a alocação de orçamento e reservas por conta e o horizonte para contas sem fatura.
- Detalhar antecipações de parcelas, exceções às recorrências e política para saldo negativo/cheque especial.
- Confirmar a ordem dos demais incrementos após o primeiro fluxo com cartão.

## 17. Critérios gerais para a futura implementação

- Manter a rotina de execução: uma API e um Angular.
- Evidenciar qual módulo está ativo, com coloração própria e identificação textual, respeitando os temas existentes.
- Provar que lançamentos pessoais não modificam dados de investimentos.
- Preservar o histórico em reajustes e cancelamentos futuros e recalcular os efeitos de correções manuais.
- Não duplicar despesas entre previsão, pagamento, cartão/fatura, transferência e reserva.
- Validar saldo por origem e projeção por data, não só consolidado.
- Manter entradas manuais e ausência de receita futura presumida.
- Testar parcelas/centavos, virada de mês/ano, recorrências anuais, atrasos, pagamentos parciais, estornos e avisos com exemplos verificáveis.
- Seguir arquitetura, precisão financeira, componentes de UI e testes do projeto; não aplicar migrations na base pessoal sem uma etapa própria autorizada.

Nenhuma dessas funcionalidades foi implementada por este documento.
