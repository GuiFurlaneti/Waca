# 08 — Pendências e gates de aprovação

**Status:** este documento não resolve pendências e **não autoriza implementação**. DEC-018 e DEC-019 estão aprovadas e não devem ser reabertas sem decisão formal.

| ID | Questão aberta | Responsável proposto | Consequência para frontend/UX |
|---|---|---|---|
| F-01 | Autenticação e recuperação de acesso do organizador | Proprietário + arquitetura | Fluxo visual de entrada não fixa login real |
| F-02 | Sessão de participante, revalidação e expiração | Arquitetura | Tela bloqueada é aprovada visualmente; mecanismo real pendente |
| F-03 | Código temporário (formato, validade, tentativas, reenvio) | Arquitetura | Não fixar quantidade de dígitos, tempo ou provedor |
| F-04 | Convite expirado/revogado, reemissão e recuperação | Arquitetura/produto | Não oferecer ação de reemissão como disponível sem regra aprovada |
| F-05 | Concorrência, persistência, idempotência e eventos financeiros | Arquitetura/domínio | Revalidar cota e convite no servidor; guardar histórico corretamente |
| F-06 | Encerramento de participação **DEC-017** e efeito no combinado | Proprietário + arquitetura | Não inventar baixa/exclusão; preservar arrecadado histórico |
| F-07 | Quem solicita, autoriza e executa anulação/correção de confirmado | Arquitetura/produto | Fluxo continua somente conceitual |
| F-08 | Dados auditáveis de autoria, vínculo e retenção de correções | Arquitetura | Histórico visual só exemplifica, não determina esquema |
| F-09 | Formatos, tamanho, armazenamento, retenção e acesso a comprovantes | Arquitetura/segurança | Anexo continua opcional; sem requisitos de upload inventados |
| F-10 | Proteção real dos dados DEC-018 (inclusive links, arquivos, logs e APIs) | Arquitetura/segurança | Testes de UI não comprovam segurança |
| F-11 | Meta independente estará no MVP? | Proprietário + ChatGPT principal | Provisoriamente omitida; decisão de escopo final pendente |
| F-12 | SVG-mestre fiel à imagem aprovada e homologação de HEX/medidas/componentes | Proprietário + design | Manter arte raster original; tokens ainda candidatos |
| F-13 | Testes de dispositivo: iOS/Safari, Android, teclado virtual, leitor de tela, zoom | QA/front futuro | Responsividade R05.1 só foi testada em viewport Chromium |
| F-14 | Contratos entre frontend futuro e API/domain C# | ChatGPT principal/arquitetura | Não definidos neste handoff |

## Gates sequenciais antes do código de produção

1. **Auditoria deste pacote:** consistência do inventário, fluxos, privacidade, tokens e artefatos originais.
2. **Decisões de produto/arquitetura:** fechar bloqueios necessários ao MVP (principalmente autenticação, sessão, convites reais e integração financeira) sem reabrir DEC-018/019.
3. **Homologação de design:** aprovar tokens exatos, logo-mestre em missão separada, responsividade e acessibilidade de uso real.
4. **Especificação técnica autorizada:** contratos de API e responsabilidades do domínio revisados pelo ChatGPT principal.
5. **Autorização expressa do proprietário:** somente então começar trabalho no repositório Waca.

## Limites da evidência existente

- **49/49** referem-se a interações locais no Chromium de um HTML de demonstração; 21 cenários foram reconstruídos de roteiro histórico no ciclo R05.1.
- Não comprova segurança, autenticação, autorização backend, persistência, transações, upload, qualidade de integração, performance ou teste em aparelho físico.
- Painel QA e alternância de papéis são **recursos exclusivos de auditoria**, não funções de usuário.
- O HTML e o resultado dos testes são copiados da versão auditada; nenhuma suíte foi rodada novamente como requisito desta consolidação documental.
