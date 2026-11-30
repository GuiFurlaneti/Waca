# WACA-UX-HANDOFF-FINAL

**Data de consolidação:** 24/11/2026  
**Estado da origem:** WACA-UX-R05.1-FINAL aprovado como referência visual e funcional pelo ChatGPT principal (49 testes reexecutados, 0 falhas, segundo devolutiva oficial).  
**Estado deste pacote:** consolidado para **nova auditoria** e planejamento de implementação futura. **NÃO É autorização para implementar.**

## Como navegar

1. Abra `prototipo/Prototipo-Waca-R05.1-FINAL.html` num navegador que aceite HTML local. Trata-se de uma demonstração autocontida com dados fictícios, não do aplicativo real.
2. Consulte `documentos/01-VISAO-ESCOPO-DECISOES.md` para o que está aprovado e o que permanece aberto.
3. Consulte `documentos/02-DESIGN-SYSTEM-E-REFERENCIA.md`, `03-INVENTARIO-TELAS-COMPONENTES.md` e `04-MAPA-DE-NAVEGACAO.md` para a implementação visual futura.
4. Consulte `documentos/05-MATRIZ-COMPORTAMENTOS.md` e `06-DADOS-INTEGRACAO-FUTURA.md` para estados e limites do contrato visual (não API).
5. Consulte `documentos/07-ACEITE-49-CENARIOS.md` para os 49 critérios de regressão herdados e o que ainda requer testes reais.
6. Consulte `documentos/08-PENDENCIAS-E-GATES.md` e `09-HANDOFF-CONSOLIDADO.md` antes de qualquer decisão de implementação.

## Conteúdo do pacote

- `referencia/`: imagem aprovada e inalterada da vaca (fonte oficial da marca; **não** SVG-mestre).
- `prototipo/`: HTML **idêntico** à versão R05.1-FINAL auditada. Não modificado nesta consolidação.
- `evidencias/`: capturas reais preservadas da suíte R05.1-FINAL; não constituem novas telas.
- `testes/`: script, log e resultados originais da suíte de 49 testes; arquivo de teste é evidência histórica **do protótipo**, não suíte de produção.
- `documentos/`: documentação consolidada e diagrama de jornadas (`MAPA-NAVEGACAO.png`).
- `MANIFESTO-SHA256.txt`: hashes de todos os conteúdos, exceto o próprio manifesto.

## Níveis de decisão

- **Aprovado como orientação UX:** direção estética, DEC-018, DEC-019, ciclo financeiro e comportamento de no-op de cota.
- **Candidato visual observado:** medidas e cores extraídas do HTML e da R04. Precisam de homologação para o frontend.
- **Pendente de arquitetura/produto:** autenticação, parâmetros de verificação, persistência, concorrência, DEC-017, comprovantes e correções autorizadas.
- **Fora do primeiro MVP:** despesas, saldo negativo, ranking público, rateio de dívidas. Meta independente **omitida nos protótipos**, mas sua inclusão/exclusão final exige confirmação.

## Referências e evidência de integridade

- Marca oficial: SHA-256 `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`.
- Protótipo R05.1-FINAL: SHA-256 `462b317a93c5f6253fcbbec4d1a5caf05c5cf6b80afeb5c009a6d50f2af87cc3`.
- Suíte documentada: 49/49, Chromium headless + Playwright, HTML carregado em memória; **não foi reexecutada como parte da simples consolidação documental**.

**Limite essencial:** não houve acesso ou alteração ao GitHub Waca, nem desenvolvimento React, API, backend, banco ou autenticação real.
