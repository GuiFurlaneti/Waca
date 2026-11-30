# 09 — Transferência do projeto: processo, fontes e riscos

## Como o projeto foi conduzido

- Cada etapa foi uma **missão** escrita pelo proprietário, com escopo fechado. A sequência típica foi: projeto → implementação local → finalização (commit, PR, CI) → correção, quando necessária → merge.
- **Regras de Git seguidas:**
  - branch por etapa a partir da `main`;
  - um commit por entrega e commits de correção separados (sem *amend* nem *rebase*);
  - sem *force push*, sem apagar branches e sem auto-merge;
  - merge **somente por "Create a merge commit"**;
  - mensagens no padrão `feat:`, `fix:`, `test:`, `ci:`, `chore:` e `docs:`.
- **Validação:** a máquina de desenvolvimento usada até 30/11/2026 (PRs #10 a #16) **não tinha Docker**. Por isso os testes de PostgreSQL foram comprovados **somente na CI**, e os relatórios sempre separaram:
  - testes executados localmente;
  - falhas reais;
  - indisponibilidade de ambiente (`DockerUnavailableException`).
- A **auditoria independente** de cada PR antes do merge fazia parte do processo.

## Fontes de verdade, em ordem

1. **Código e testes da `main`.** Em caso de conflito, prevalecem sobre qualquer documento.
2. **Descrições dos PRs** no GitHub (#1 a #15): regras, decisões aplicadas, testes e riscos de cada etapa.
3. **Esta pasta `docs/`**: consolidação de 30/11/2026, verificada contra o código (`main` em `7b76178`).
4. **Pacote de marca** em `docs/brand/`: fonte atual dos vetores.
5. **Pacote UX** em `docs/ux/WACA-UX-HANDOFF-FINAL/`: experiência, privacidade e critérios de aceite **do protótipo**.
6. **LEIA-ME dentro dos projetos**: corretos na época em que foram escritos. Os trechos desatualizados estão listados no doc 01.

## Riscos de transferência

| Risco | Impacto | Mitigação |
|---|---|---|
| Ler o protótipo como implementação | Prometer funcionalidades inexistentes | Use a legenda do doc 01; o backend real está descrito nos docs 03 a 05 |
| Duas classes `Vaquinha` (legado em `Entidades` e nova em `Vaquinhas`) | Usar o modelo errado e reintroduzir meta e despesas (contra D-07 e D-08) | Use só `Waca.Domain.Vaquinhas.Vaquinha`; a remoção do legado precisa de missão própria |
| Decisões só nas descrições dos PRs ou em documentos fora do repositório (D-06, D-07, D-08, D-14, Q-01 a Q-08) | Perda de contexto | Peça ao proprietário os textos originais e versione-os em `docs/` |
| Relaxar `ValidarInicializacao` para conseguir rodar em produção | Exposição sem e-mail real, sem chaves protegidas e com hosts abertos | Resolver os requisitos da etapa 9 do roadmap |
| Testes de banco não executados localmente | Defeitos só aparecem na CI (já aconteceu no MVP-04B e no MVP-04C1) | Usar Docker local ou esperar a CI; procurar contagens fixas nos testes antigos antes de publicar |
| Uso da marca fora da orientação vigente (por exemplo, logo branca sobre o verde pastel, ou a capa `waca-06` publicada) | Baixa legibilidade; publicação de imagem não homologada | Seguir `docs/brand/LEIA-ME.md` (contraste e matriz de imagens) |
| Imagens conceituais (R03) e protótipo tomados como telas reais | Expectativa falsa de frontend implementado | São composições estáticas; o React não existe |
| Retrato datado | Documentos desatualizados depois de novos merges | Conferir o GitHub primeiro (`docs/10-CONTINUE-DAQUI.md`) |
| Configuração sem segredos versionados | Ambiente local que não sobe sem orientação | Doc 06; não versionar chaves nem connection strings |
| Fixtures do UX (Ana, Bruno, Carla, Davi) | Virar dados obrigatórios do domínio | São exemplos de critério de aceite, não dados de produção |
| Tokens de design candidatos | Virarem padrão sem homologação | Homologação de design (gate 3 do UX) |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` na hospedagem | Confiança em qualquer proxy; o limite por IP fica contornável | Usar só `Waca:Proxy` com proxies conhecidos |

## Lista de verificação para quem assume

1. Leia [`10-CONTINUE-DAQUI.md`](10-CONTINUE-DAQUI.md) e confira no GitHub o estado da `main`, dos PRs abertos e do ruleset `protecao-main`.
2. Rode `dotnet build` e `dotnet test` (com Docker) e compare as contagens com o doc 01 e o doc 06.
3. Leia os docs 02 (decisões) e 05 (segurança) antes de propor endpoints.
4. Abra o protótipo HTML, leia `08-PENDENCIAS-E-GATES.md` do pacote UX e veja a marca em `docs/brand/`.
5. Obtenha do proprietário: textos de Q-01 a Q-08 e de D-06, decisão sobre DEC-017, homologação da paleta da marca, provedor de e-mail e hospedagem.
6. Só então planeje o MVP-05, como uma missão com escopo fechado.
