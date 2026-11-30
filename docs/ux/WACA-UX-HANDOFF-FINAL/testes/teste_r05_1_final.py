"""Testes automatizados de UX de demonstração (HTML isolado WACA-UX-R05.1-FINAL).
Chromium headless + Playwright. Não acessa API nem repositório Waca.
Usa page.set_content porque políticas do ambiente restringem file:// e localhost.
"""
from pathlib import Path
from playwright.sync_api import sync_playwright
import json, traceback

BASE = Path(__file__).resolve().parent
HTML = (BASE / 'Prototipo-Waca-R05.1-FINAL.html').read_text(encoding='utf-8')
EVID = BASE/'evidencias'
EVID.mkdir(exist_ok=True)
results=[]
console_errors=[]


def do(page, name):
    page.evaluate('(a) => action(a)', name)


def fast(page):
    page.clock.fast_forward(850)


def do_success(page,name):
    do(page,name);fast(page)


def set_field(page,name,value):
    page.locator(f'#f-{name}').fill(value)


def get(page,code):
    return page.evaluate(code)


def check(name,func):
    try:
        evidence=func() or ''
        results.append({'cenario':name,'resultado':'APROVADO','evidencia':str(evidence)})
        print('OK',name)
    except Exception as e:
        results.append({'cenario':name,'resultado':'FALHA','erro':str(e)})
        print('FAIL',name, str(e))
        traceback.print_exc()


def state(page):
    return get(page,'JSON.parse(JSON.stringify(s))')


def reset(page):
    do(page,'reset')


def fixture(page):
    do(page,'load-fixture')


def save_screen(page,name):
    out=EVID/f'{name}.png'
    page.locator('.frame').screenshot(path=str(out))
    return out.name


def accepted_davi(page):
    fixture(page)
    do(page,'open-demo-invite')
    do(page,'p-code')
    set_field(page,'code','TESTE')
    do_success(page,'verify-code')
    assert state(page)['verified']
    assert state(page)['page']=='p-accept'
    do_success(page,'accept-invite')
    assert state(page)['daviActive'] and state(page)['invitation']['status']=='accepted'


def get_bruno_to_pay(page):
    fixture(page);do(page,'switch-bruno');do(page,'p-contribution');do(page,'p-pay')


def declare_bruno(page,amount='40'):
    do(page,'switch-bruno');do(page,'p-pay');set_field(page,'payAmount',amount)
    do_success(page,'send-payment')
    assert state(page)['page']=='p-sent'


def admin_reject_latest(page,reason='Comprovante não corresponde ao recebimento.'):
    do(page,'switch-admin')
    p=state(page)['brunoPayments'][-1]
    do(page,'org-review-'+p['id'])
    do(page,'org-reject')
    set_field(page,'reason',reason)
    do_success(page,'save-rejection')


def admin_confirm_latest(page):
    do(page,'switch-admin')
    p=state(page)['brunoPayments'][-1]
    do(page,'org-review-'+p['id'])
    do_success(page,'confirm-payment')


with sync_playwright() as pw:
    browser=pw.chromium.launch(executable_path='/usr/bin/chromium',headless=True,args=['--no-sandbox'])
    context=browser.new_context(viewport={'width':390,'height':844})
    page=context.new_page()
    page.on('pageerror',lambda e:console_errors.append(str(e)))
    page.clock.install()
    page.set_content(HTML,wait_until='load')

    # 21 casos legados R05: mesma intenção de aceitação, exercitada novamente no HTML R05.1.
    def old01():
        reset(page)
        assert 'Waca' in page.title() and page.locator('.brand img').count()==1
        assert page.locator('.brand img').get_attribute('src').startswith('data:image/png;base64,')
        return save_screen(page,'01-entrada')
    check('R05-01 Marca original e abertura',old01)

    def old02():
        reset(page);do(page,'start-org')
        assert 'Nenhuma vaquinha' in page.locator('.screen').inner_text()
        do(page,'org-create');set_field(page,'fundName','');do(page,'save-fund')
        assert 'Informe o nome' in page.locator('.err').inner_text()
        set_field(page,'fundName','Grupo de viagem');do_success(page,'save-fund')
        assert state(page)['fundCreated'] and state(page)['fundName']=='Grupo de viagem'
        return save_screen(page,'02-criado')
    check('R05-02 Organizador vazio, validação, criação e carregamento',old02)

    def old03():
        fixture(page)
        assert get(page,'combined()')==43000
        do(page,'open-demo-invite');do(page,'p-code')
        set_field(page,'code','TESTE');do_success(page,'verify-code')
        assert get(page,'combined()')==43000
        do_success(page,'accept-invite')
        assert get(page,'combined()')==55000
        assert state(page)['invitation']['status']=='accepted'
    check('R05-03 Convite DEC-019 e contabilização após ativação',old03)

    def old04():
        accepted_davi(page);do(page,'p-people')
        txt=page.locator('.content').inner_text()
        assert all(name in txt for name in ['Ana','Bruno','Carla','Davi'])
        assert 'R$ 180' not in txt and 'R$ 60' not in txt and 'R$ 80' not in txt
        return save_screen(page,'03-privacidade-lista')
    check('R05-04 DEC-018 nomes sem valores de terceiros',old04)

    def old05():
        accepted_davi(page);do(page,'p-pay')
        set_field(page,'payAmount','40');do_success(page,'send-payment')
        assert get(page,'collected()')==21000
        latest=state(page)['daviPayments'][-1]
        do(page,'switch-admin');do(page,'org-review-'+latest['id']);do_success(page,'confirm-payment')
        assert get(page,'collected()')==25000
    check('R05-05 Davi declara e organizador confirma',old05)

    def old06():
        fixture(page);do(page,'org-quota')
        set_field(page,'brunoQuota','139');do(page,'save-quota')
        assert 'mínimo' in page.locator('.err').inner_text().lower()
        assert state(page)['brunoQuota']==18000
        set_field(page,'brunoQuota','140');do_success(page,'save-quota')
        assert state(page)['brunoQuota']==14000 and len(state(page)['quotaChanges'])==1
    check('R05-06 Cota 139 bloqueada e 140 aceita com histórico',old06)

    def old07():
        get_bruno_to_pay(page)
        set_field(page,'payAmount','41');do(page,'send-payment')
        assert 'Valor acima do disponível' in page.locator('.err').inner_text()
        set_field(page,'payAmount','40');do_success(page,'send-payment')
        assert get(page,'brunoPending()')==12000 and get(page,'availableBruno()')==0
        return save_screen(page,'04-pagamento-em-analise')
    check('R05-07 Pagamento 41 bloqueado e 40 pendente',old07)

    def old08():
        get_bruno_to_pay(page);set_field(page,'payAmount','40');do_success(page,'send-payment')
        do(page,'switch-admin');rec=state(page)['brunoPayments'][-1]
        do(page,'org-review-'+rec['id']);do(page,'org-reject');do(page,'save-rejection')
        assert 'obrigatório' in page.locator('.err').inner_text()
        set_field(page,'reason','Não localizado no extrato');do_success(page,'save-rejection')
        assert get(page,'availableBruno()')==4000
        do(page,'switch-bruno');do(page,'p-history')
        assert 'Não localizado no extrato' in page.locator('.screen').inner_text()
    check('R05-08 Rejeição motivada libera limite e mantém histórico',old08)

    def old09():
        get_bruno_to_pay(page);set_field(page,'payAmount','40');do_success(page,'send-payment')
        assert get(page,'collected()')==21000
        admin_confirm_latest(page)
        assert get(page,'collected()')==25000
    check('R05-09 Somente confirmação aumenta arrecadado',old09)

    def old10():
        fixture(page);do(page,'switch-bruno');do(page,'return-expired')
        assert state(page)['page']=='p-expired'
        assert 'R$ 180' not in page.locator('.screen').inner_text()
        do_success(page,'revalidate-session')
        assert state(page)['page']=='p-home' and state(page)['sessionValid']
    check('R05-10 Sessão expirada oculta e revalidação retorna',old10)

    def old11():
        fixture(page);do(page,'org-quota');set_field(page,'brunoQuota','140')
        do(page,'set-network');do_success(page,'save-quota')
        assert state(page)['brunoQuota']==18000 and state(page)['draft']['brunoQuota']=='140'
        assert 'Falha de rede' in page.locator('.screen').inner_text()
    check('R05-11 Erro de rede mantém rascunho',old11)

    def old12():
        fixture(page);do(page,'org-quota');do(page,'set-uncertain');do_success(page,'save-quota')
        assert state(page)['uncertain'] and state(page)['brunoQuota']==18000
        do(page,'save-quota');assert state(page)['brunoQuota']==18000
        do(page,'check-uncertain');assert not state(page)['uncertain']
    check('R05-12 Resultado incerto bloqueia reenvio',old12)

    def old13():
        fixture(page);do(page,'org-quota');set_field(page,'brunoQuota','140')
        do(page,'set-concurrent');do_success(page,'save-quota')
        assert state(page)['brunoQuota']==18000 and state(page)['draft']['brunoQuota']=='140'
        assert 'mudaram' in page.locator('.screen').inner_text()
    check('R05-13 Concorrência mantém cota e rascunho',old13)

    def old14():
        fixture(page);do(page,'force-invalid-invite');assert state(page)['invitation']['status']=='invalid'
        assert 'indisponível' in page.locator('.screen').inner_text()
        fixture(page);do(page,'expire-invite');do(page,'view-current-invite')
        assert 'expirado' in page.locator('.screen').inner_text()
    check('R05-14 Convite inválido / expirado',old14)

    def old15():
        fixture(page);do(page,'org-history');do(page,'org-correction')
        assert 'Nenhuma anulação será executada' in page.locator('.screen').inner_text()
    check('R05-15 Correção financeira conceitual não executa anulação',old15)

    for idx,w in enumerate([360,390,430,820,1280],16):
        def responsive(w=w):
            page.set_viewport_size({'width':w,'height':844})
            fixture(page);do(page,'org-quota')
            full=page.evaluate('({client:document.documentElement.clientWidth,scroll:document.documentElement.scrollWidth})')
            assert full['scroll']<=full['client'],full
            return f'{w}px: {full}'
        check(f'R05-{idx:02d} Responsividade sem scroll horizontal {w}px',responsive)

    def old21():
        page.set_viewport_size({'width':390,'height':600})
        fixture(page);do(page,'org-quota');page.locator('#f-brunoQuota').focus()
        assert page.evaluate('document.activeElement.id')=='f-brunoQuota'
        assert page.locator('[data-action="save-quota"]').count()==1
    check('R05-21 Foco e CTA em viewport curto',old21)

    # R05.1 casos de borda adicionados.
    def money_invalid(kind,value):
        fixture(page)
        if kind=='quota':
            do(page,'org-invite');set_field(page,'quota',value);do(page,'save-invite')
            assert page.locator('#f-quota').input_value()==value
            assert 'frações de centavo' in page.locator('.err').inner_text()
            assert get(page,'combined()')==43000 and state(page)['invitation']['quotaCents']==12000
        elif kind=='edit':
            do(page,'org-quota');set_field(page,'brunoQuota',value);do(page,'save-quota')
            assert page.locator('#f-brunoQuota').input_value()==value
            assert 'frações de centavo' in page.locator('.err').inner_text()
            assert get(page,'combined()')==43000 and state(page)['brunoQuota']==18000
        else:
            do(page,'switch-bruno');do(page,'p-pay');set_field(page,'payAmount',value);do(page,'send-payment')
            assert page.locator('#f-payAmount').input_value()==value
            assert 'frações de centavo' in page.locator('.err').inner_text()
            assert get(page,'collected()')==21000 and len(state(page)['brunoPayments'])==0
    for kind,value in [('quota','0.001'),('quota','140.005'),('edit','140.005'),('pay','0.001'),('pay','10.501')]:
        check(f'R05.1 precisão rejeita {kind}={value}',lambda kind=kind,value=value:money_invalid(kind,value) or (save_screen(page,f'05-invalid-{kind}') if kind=='edit' else ''))

    def valid_decimal(value,expected_cents):
        fixture(page);do(page,'org-invite');set_field(page,'quota',value);do_success(page,'save-invite')
        assert state(page)['invitation']['quotaCents']==expected_cents
        assert state(page)['invitation']['status']=='pending'
        assert get(page,'combined()')==43000
    for val, cents in [('140.00',14000),('0.01',1),('10.50',1050),('10.500',1050)]:
        check(f'R05.1 precisão convite aceita {val}',lambda val=val,cents=cents:valid_decimal(val,cents))

    def valid_edit():
        fixture(page);do(page,'org-quota');set_field(page,'brunoQuota','140.000');do_success(page,'save-quota')
        assert state(page)['brunoQuota']==14000
        assert get(page,'combined()')==39000
    check('R05.1 edição permite zeros adicionais e centavos exatos',valid_edit)

    def valid_payment():
        get_bruno_to_pay(page);set_field(page,'payAmount','10.500');do_success(page,'send-payment')
        assert state(page)['brunoPayments'][-1]['amountCents']==1050
        assert get(page,'availableBruno()')==2950
    check('R05.1 pagamento aceita 10.500 como 10.50',valid_payment)

    def revoke_after_verified():
        fixture(page);do(page,'open-demo-invite');do(page,'p-code');set_field(page,'code','TESTE');do_success(page,'verify-code')
        assert state(page)['page']=='p-accept'
        do(page,'revoke-invite');do(page,'accept-invite')
        a=state(page)
        assert not a['daviActive'] and a['invitation']['status']=='revoked'
        assert get(page,'combined()')==43000
        assert 'revogado' in page.locator('.screen').inner_text()
        return save_screen(page,'06-revogado-apos-verificacao')
    check('R05.1 revogado após verificação não pode aceitar',revoke_after_verified)

    def revocation_during_accept():
        fixture(page);do(page,'open-demo-invite');do(page,'p-code');set_field(page,'code','TESTE');do_success(page,'verify-code')
        do(page,'accept-invite')
        assert state(page)['busy']
        do(page,'revoke-invite')
        fast(page)
        assert not state(page)['daviActive'] and get(page,'combined()')==43000
        assert state(page)['invitation']['status']=='revoked'
    check('R05.1 revogação durante aceite bloqueia conclusão tardia',revocation_during_accept)

    def reverse_after_accept():
        accepted_davi(page)
        do(page,'back')
        assert state(page)['page']=='p-home'
        do(page,'p-accept')
        assert state(page)['page']=='p-home'
        do(page,'decline-invite')
        assert state(page)['invitation']['status']=='accepted'
        assert state(page)['daviActive'] and get(page,'combined()')==55000
        return save_screen(page,'07-ativo-sem-retorno-para-aceite')
    check('R05.1 não reabre aceite nem recusa convite ativo',reverse_after_accept)

    def rejected_then_redeclare():
        get_bruno_to_pay(page);set_field(page,'payAmount','40');do_success(page,'send-payment')
        first=state(page)['brunoPayments'][0]['id']
        admin_reject_latest(page,'Transferência não localizada')
        declare_bruno(page,'40')
        a=state(page)
        assert len(a['brunoPayments'])==2
        assert a['brunoPayments'][0]['id']==first
        assert a['brunoPayments'][0]['status']=='rejected'
        assert a['brunoPayments'][1]['status']=='pending'
        assert get(page,'brunoPending()')==12000 and get(page,'collected()')==21000
        do(page,'p-history')
        text=page.locator('.screen').inner_text()
        assert 'Transferência não localizada' in text and text.count('LAN-')>=2
        screenshot=save_screen(page,'08-dois-lancamentos-bruno')
        do(page,'switch-admin');do(page,'org-history')
        admin=page.locator('.screen').inner_text()
        assert first in admin and a['brunoPayments'][1]['id'] in admin
        return screenshot
    check('R05.1 Bruno rejeita e redeclara com dois lançamentos preservados',rejected_then_redeclare)

    def rejected_then_redeclare_davi():
        accepted_davi(page)
        do(page,'p-pay');set_field(page,'payAmount','40');do_success(page,'send-payment')
        one=state(page)['daviPayments'][0]['id']
        do(page,'switch-admin');do(page,'org-review-'+one);do(page,'org-reject')
        set_field(page,'reason','Valor não identificado');do_success(page,'save-rejection')
        do(page,'view-current-invite') # accepted redirects directly to home; deliberate QA.
        do(page,'p-pay');set_field(page,'payAmount','40');do_success(page,'send-payment')
        assert len(state(page)['daviPayments'])==2
        assert state(page)['daviPayments'][0]['status']=='rejected'
        do(page,'p-history')
        assert 'Valor não identificado' in page.locator('.screen').inner_text()
        return save_screen(page,'09-dois-lancamentos-davi')
    check('R05.1 Davi conserva recusado após segunda declaração',rejected_then_redeclare_davi)

    def expiry_route():
        fixture(page);do(page,'switch-bruno');do(page,'return-expired')
        for private in ['p-home','p-contribution','p-pay','p-sent','p-history','p-people','p-activation']:
            do(page,private)
            assert state(page)['page']=='p-expired',(private,state(page)['page'])
            assert 'R$ 180' not in page.locator('.screen').inner_text()
        # Captura o BLOQUEIO efetivo, não a tela de seleção de cenários QA.
        assert state(page)['page']=='p-expired'
        assert 'Sessão expirada' in page.locator('.screen').inner_text()
        evidence=save_screen(page,'10-sessao-expirada-bloqueio')
        do(page,'back')
        assert 'R$ 180' not in page.locator('.screen').inner_text()
        return evidence
    check('R05.1 sessão expirada protege todos os acessos internos',expiry_route)

    def privacy_again():
        accepted_davi(page);do(page,'p-home')
        visible=page.locator('.screen').inner_text()
        assert 'R$ 180' not in visible and 'R$ 80' not in visible
        do(page,'p-people')
        assert 'Bruno' in page.locator('.screen').inner_text()
        assert 'Cota R$' not in page.locator('.screen').inner_text()
    check('R05.1 regressão DEC-018 no resumo e lista do Davi',privacy_again)

    # Test R05.1 all five widths again, scoped to sensitive screens.
    for width in [360,390,430,820,1280]:
        def responsive_new(w=width):
            page.set_viewport_size({'width':w,'height':844})
            fixture(page);do(page,'org-quota')
            dims=page.evaluate('({client:document.documentElement.clientWidth,scroll:document.documentElement.scrollWidth})')
            assert dims['scroll']<=dims['client'],dims
            if w in [390,1280]:return save_screen(page,f'11-responsivo-{w}')
            return json.dumps(dims)
        check(f'R05.1 regressão responsividade {width}px',responsive_new)

    # R05.1-FINAL — operação de edição idempotente conforme WACA-DOMAIN-03-02.
    def noop_quota(value):
        fixture(page);do(page,'org-quota')
        before=state(page)
        money_before={
            'quota':before['brunoQuota'],
            'combined':get(page,'combined()'),
            'collected':get(page,'collected()'),
            'confirmed':get(page,'brunoConfirmed()'),
            'pending':get(page,'brunoPending()'),
            'available':get(page,'availableBruno()'),
            'quotaChanges':before['quotaChanges'],
            'audit':before['audit']
        }
        set_field(page,'brunoQuota',value)
        do(page,'save-quota')
        after=state(page)
        assert after['page']=='org-quota', after['page']
        assert not after['busy'] and not after['uncertain']
        assert after['draft']['brunoQuota']==value
        assert after['errors']=={}
        assert after['flash']=='A cota já possui esse valor'
        assert 'A cota já possui esse valor' in page.locator('.screen').inner_text()
        assert page.locator('.screen .info[role="status"]').count()==1
        assert page.locator('.screen .info.bad').count()==0
        # A mensagem neutra deve estar visível na área útil sem precisar rolar.
        assert page.locator('.screen .info[role="status"]').evaluate("el => {const a=el.getBoundingClientRect(), v=document.querySelector('.content').getBoundingClientRect();return a.top>=v.top && a.bottom<=v.bottom}")
        money_after={
            'quota':after['brunoQuota'],
            'combined':get(page,'combined()'),
            'collected':get(page,'collected()'),
            'confirmed':get(page,'brunoConfirmed()'),
            'pending':get(page,'brunoPending()'),
            'available':get(page,'availableBruno()'),
            'quotaChanges':after['quotaChanges'],
            'audit':after['audit']
        }
        assert money_before==money_after, (value,money_before,money_after)
        assert money_after['quota']==18000 and money_after['combined']==43000
        if value=='180.000':
            return save_screen(page,'no-op-cota-180-equivalente')
    for value in ['180','180.00','180.000']:
        check(f'R05.1-FINAL cota 180 equivalente {value} sem histórico',lambda value=value:noop_quota(value))

    def noop_after_change():
        fixture(page);do(page,'org-quota')
        set_field(page,'brunoQuota','140.00');do_success(page,'save-quota')
        b=state(page)
        assert b['brunoQuota']==14000 and len(b['quotaChanges'])==1
        do(page,'org-quota')
        set_field(page,'brunoQuota','140.000');do(page,'save-quota')
        a=state(page)
        assert a['brunoQuota']==14000 and len(a['quotaChanges'])==1
        assert a['quotaChanges']==b['quotaChanges'] and a['audit']==b['audit']
        assert get(page,'combined()')==39000 and get(page,'availableBruno()')==0
        assert a['flash']=='A cota já possui esse valor'
    check('R05.1-FINAL cota alterada depois equivalência sem novo histórico',noop_after_change)

    def noop_does_not_mask_invalid():
        fixture(page);do(page,'org-quota')
        set_field(page,'brunoQuota','180.001');do(page,'save-quota')
        assert 'frações de centavo' in page.locator('.err').inner_text()
        assert state(page)['brunoQuota']==18000 and state(page)['quotaChanges']==[]
        assert state(page)['draft']['brunoQuota']=='180.001'
    check('R05.1-FINAL no-op não desativa validação de fração de centavo',noop_does_not_mask_invalid)

    assert not console_errors, f'Erros JS de página: {console_errors}'
    browser.close()

report={'total':len(results),'aprovados':sum(x['resultado']=='APROVADO' for x in results),'falhas':sum(x['resultado']=='FALHA' for x in results),'ambiente':'Chromium headless + Playwright; set_content em memória (file:// e localhost bloqueados nesta sandbox)','testes':results,'erros_js':console_errors}
(BASE/'RESULTADOS-R05.1-FINAL.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('TOTAL',report['aprovados'],'/',report['total'],'FALHAS',report['falhas'])
if report['falhas']:
    raise SystemExit(1)
