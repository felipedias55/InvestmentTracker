# Android para uso pessoal

## Ordem e escopo

Projeto futuro. O trabalho de Android começa após a conclusão do módulo de controle de gastos. A primeira versão será para uso pessoal em Android, com distribuição privada. Publicação em loja fica para eventual reconsideração. [Plano de Finanças pessoais](plano-financas-pessoais.md)

## Uma base de dados para computador e celular

O computador e o celular usam a mesma instância da `InvestmentTracker.Api`, ligada à mesma base SQL Server. A API continua responsável pelas regras e pela persistência. Um lançamento gravado em um dispositivo estará disponível ao consultar os dados no outro.

O ponto de partida é reaproveitar o Angular responsivo, incluindo Investimentos e Finanças pessoais no mesmo frontend. A escolha entre PWA e pacote Android com Capacitor fica para a etapa móvel. A escolha do formato é independente de onde a API e o banco rodam.

## Acesso e custo de operação

| Cenário | Como funciona |
| --- | --- |
| Em casa | Acesso pelo navegador Android na rede local, com o PC e a aplicação em execução. |
| Fora de casa com o PC ligado | Acesso à API por rede privada, como uma VPN pessoal. O SQL Server permanece no PC e o celular passa pela API. |
| Com o PC desligado | Hospedar a aplicação e a base em equipamento sempre ligado ou em serviço de hospedagem. Se escolher nuvem, planejar a migração da base atual e usar a mesma instância para os dois dispositivos. |

A contratação de nuvem continua em aberto. O teste na rede de casa reaproveita o equipamento existente. Se for necessário acesso externo, definir autenticação, HTTPS e acesso privado conforme o cenário escolhido. O SQL Server fica acessível à API.

## Sequência proposta

1. Com Finanças pessoais concluído, testar no navegador Android pela rede de casa. Validar cadastro de gasto, consulta de fatura e seleção de imagem de um item de compras.
2. Escolher PWA para instalação pelo navegador ou Capacitor caso haja interesse em um pacote Android. Validar os fluxos no aparelho com a mesma API e base.
3. Definir acesso fora de casa se houver necessidade no uso pessoal. Hospedagem e operação com o PC desligado ficam como escolha posterior.

O funcionamento inicial depende de conexão com a API. Lançar despesas offline e sincronizar posteriormente é uma evolução separada, com regras para lançamentos pendentes, duplicatas e conflitos de edição.
