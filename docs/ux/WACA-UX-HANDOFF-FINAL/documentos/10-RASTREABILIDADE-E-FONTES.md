# 10 — Rastreabilidade e fontes consolidadas

Este arquivo demonstra de onde vieram as afirmações de UX. **Os arquivos de fonte listados estavam disponíveis no ambiente de preparação e foram inspecionados; somente artefatos necessários foram copiados para o pacote.** Não buscar equivalentes externos nem substituir a referência aprovada por uma imagem gerada.

| Prioridade | Fonte revisada | Usada para |
|---|---|---|
| 1 | Devolutiva oficial **WACA-UX-HANDOFF-FINAL**, 24/11/2026 | Status aprovado como referência, 49 testes reexecutados, escopo da consolidação, proibição de código de produção |
| 1 | `/mnt/data/WACA-UX-R05.1-FINAL/Prototipo-Waca-R05.1-FINAL.html` | Páginas e componentes presentes, microcópias, comportamento local, estilos observados, IDs dos cenários |
| 1 | `/mnt/data/WACA-UX-R05.1-FINAL/RESULTADOS-R05.1-FINAL.json` e `teste_r05_1_final.py` | Lista integral dos 49 testes históricos; sem extrapolar para aceite real de API/segurança |
| 1 | `/mnt/data/WACA-REFERENCIA-VISUAL-APROVADA.png` | Identidade original da vaca, mantida byte a byte |
| 2 | `WACA-UX-R03-AUDITORIA/WACA-UX-RULES-01-R03.md` | DEC-018, DEC-019, política de dados por papel, exemplo financeiro T0/T1/T2 |
| 2 | `WACA-UX-R04-AUDITORIA/documentos/WACA-DS-01-R04.md` | Tokens candidatos, contraste, responsividade e limitações |
| 2 | `WACA-UX-R04-AUDITORIA/documentos/WACA-WIREFRAMES-HIFI-R04.md` | Catálogo de superfícies, estados e microcópias originais, posteriormente corrigidos em R04.1/R05.1 |
| 2 | `WACA-UX-R05.1-AUDITORIA/documentos/MAPA-TRANSICOES-R05.1.md` | Exceções de convite, pagamentos independentes e guarda de sessão |
| 2 | `WACA-UX-R05.1-AUDITORIA/documentos/PROBLEMAS-E-PENDENCIAS-R05.1.md` e `WACA-UX-R04.1-AUDITORIA/documentos/WACA-R04.1-PENDENCIAS.md` | Limitações de integração, segurança, histórico, DEC-017 e acessibilidade |
| 3 | `WACA-UX-R05.1-FINAL/test-run.log` e capturas | Corroboração do relatório de 49 testes e de estados verificados |

## Política de prevalência

1. As decisões **DEC-018** e **DEC-019** e os requisitos financeiros da auditoria prevalecem sobre propostas antigas.
2. A **UX-R05.1-FINAL auditada** prevalece sobre telas e fluxos desatualizados da R04/R05 para comportamentos corrigidos.
3. A **imagem original aprovada** prevalece sobre pranchas geradas que tenham alterado traços da vaca.
4. Tokens específicos são **candidatos**, não “aprovados” pelo simples fato de existirem no CSS do protótipo.
5. Regras técnicas pendentes não podem ser inferidas de UI simulada nem de fixtures.

## Integridade e controles documentais

- SHA-256 da marca: `66d6ea95f45b0c063e28c9eb4667303024f2c91449993f664d1be3e1b8dd3f23`.
- SHA-256 do HTML R05.1-FINAL: `462b317a93c5f6253fcbbec4d1a5caf05c5cf6b80afeb5c009a6d50f2af87cc3`.
- O manifesto do pacote permite verificar todos os arquivos entregues, mas **não substitui auditoria de segurança**.
- A documentação consolidada e o diagrama foram **novos arquivos de handoff**; o protótipo, a marca, os testes e as capturas **não foram modificados**.
