"""Join curated product/edition identities to downloaded primary register rows.
Never infer validity from a vendor claim, a similar name, or a later certificate.
"""
import csv,json,re,hashlib
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent
FSTEC='https://reestr.fstec.ru/reg3?option=com_rajax&module=rfiles&method=download&format=file&mod=209&file=1'
FSB='http://clsz.fsb.ru/files/download/svedeniya_po_sertifikatam_051126.doc'

def enrich(facts):
    raw=BASE/'sources/raw/certificate-registers/fstec-1.dat'
    rows={r[0]:r for r in list(csv.reader(raw.open(encoding='utf-8-sig',newline='')))[1:]}
    digest=hashlib.sha256(raw.read_bytes()).hexdigest()
    fsb=json.loads((BASE/'sources/fsb-certificate-register-selection.json').read_text(encoding='utf-8'))
    fsb={r['Number']:r for r in fsb}
    def add(id,num,version,trust,level,scheme,families,authority='ФСТЭК',crypto=None):
        facts[id]['Profiles'].append(dict(Number=num,Version=version,TrustLevel=trust,ProtectionClass=level,Scheme=scheme,Families=families,Authority=authority,CryptoClasses=crypto or [],Until=''))
    add('secret-net','3745','Secret Net Studio · исполнение №3745',4,5,'СВТ',['access','endpoint'])
    add('usergate','3905','Межсетевой экран UserGate · исполнение №3905',4,4,'МЭ',['network'])
    add('ptnad','4042','PT Network Attack Discovery · исполнение №4042',4,4,'СОВ',['intrusion'])
    add('vgate','2308','vGate R2 · исполнение №2308',4,5,'СВТ',['virtual'])
    add('ptisim','4182','PT ISIM · исполнение №4182',4,4,'СОВ',['iot'])
    add('ug-siem','5073','UserGate SIEM · исполнение №5073',4,0,'ТУ',['audit','incident'])
    add('siem','4980','MaxPatrol SIEM · необходимо подтвердить исполнение по формуляру',4,0,'ТУ',['audit','incident'])
    add('vm','4980','MaxPatrol VM · необходимо подтвердить исполнение по формуляру',4,0,'ТУ',['vulnerability','updates'])
    add('redcheck','3172','RedCheck · исполнение №3172',4,0,'ТУ',['vulnerability','updates'])
    add('cyber-backup','4337','Кибер Бэкап · исполнение №4337',4,0,'ТУ',['availability'])
    for cls,executions in [('КС1','1, 4'),('КС2','2, 5'),('КС3','3, 6')]:
        add('vip-csp','СФ/124-4702','ViPNet CSP 4.4.8 · '+cls+' · исполнения '+executions+' по №4702',0,0,'Не установлен',['crypto'],'ФСБ',[cls])
    # Separate actual certificates and executions, rather than one aggregate class list.
    facts['sterra']['Profiles']=[]
    for num in ['СФ/114-5056','СФ/124-5057','СФ/124-5054','СФ/114-5058','СФ/124-5059','СФ/124-5055']:
        if num not in fsb:continue
        row=fsb[num]
        assert '5.0' in row['Name'] and 'С-Терра Шлюз' in row['Name']
        classes=sorted(set(re.findall(r'КС[123]',row['Name'])))
        assert len(classes)==1
        add('sterra',num,' '.join(row['Name'].split()),0,0,'Не установлен',['crypto'],'ФСБ',classes)
    replacements={'rubackup':('4879','ТУ'),'garda-db':('4443','ТУ'),'garda-ddos':('5013','Защита от отказа в обслуживании')}
    identities={
      'secret-net':'Secret Net Studio','dallas':'Dallas Lock 8.0','drweb':'Dr.Web Enterprise','drweb-mail':'Dr.Web Enterprise',
      'kes':'Kaspersky Endpoint Security','vipnet':'ViPNet Coordinator HW 5','usergate':'UserGate','ptnad':'Network Attack Discovery',
      'siem':'MaxPatrol','vm':'MaxPatrol','ug-siem':'UserGate SIEM','rv-siem':'R-Vision Security Information','redcheck':'RedCheck',
      'scaner':'Сканер-ВС','rubackup':'RuBackup','cyber-storage':'Кибер Хранилище','cyber-backup':'Кибер Бэкап','vgate':'vGate R2',
      'dallas-vi':'Dallas Lock','luntry':'Luntry','kcs':'Kaspersky Security для контейнеров','garda-waf':'Гарда WAF',
      'dallas-waf':'WAF','garda-db':'Гарда DBF','red-db':'Ред База Данных','safe-mobile':'SafeMobile','aurora-center':'Аврора Центр',
      'garda-ddos':'Гарда Anti-DDoS','ptisim':'Industrial Security Incident Manager','kics':'Industrial CyberSecurity for Networks','ksmg':'Secure Mail Gateway'}
    for id,f in facts.items():
        notes=[]
        for p in f['Profiles']:
            if id in replacements:p['Number'],p['Scheme']=replacements[id]
            if p['Authority']=='ФСТЭК':
                row=rows.get(p['Number']);p['RegistrySourceUrl']=FSTEC;p['RegistrySha256']=digest;p['RegistryEdition']='04.12.2026'
                if row:
                    assert identities[id].casefold() in row[3].replace('\xa0',' ').casefold(),(id,p['Number'],row[3])
                    p.update(RegisteredName=row[3],RegisteredRequirements=row[4],Until=row[2],ValidFrom=row[1],SupportUntil=row[10])
                    # Preserve known edition-specific classes when registry lists several executions.
                    trust=re.findall(r'Требования доверия\((\d)\)',row[4])
                    if p['TrustLevel']==0 and len(set(trust))==1:p['TrustLevel']=int(trust[0])
                    assert p['TrustLevel']==0 or str(p['TrustLevel']) in trust,(id,'trust mismatch',p['Number'])
                    patterns={'СВТ':r'РД СВТ\((\d)\)','МЭ':r'ИТ\.МЭ\.[А-ЯA-Z]+(\d)','САВЗ':r'ИТ\.САВЗ\.[А-ЯA-Z]+(\d)','СОВ':r'ИТ\.СОВ\.[А-ЯA-Z]+(\d)','СУБД':r'Требования к СУБД\((\d)\)','Защита от отказа в обслуживании':r'Требования к СЗИ от DDoS\((\d)\)'}
                    if p['ProtectionClass']>0:
                        levels=re.findall(patterns[p['Scheme']],row[4],re.I)
                        assert str(p['ProtectionClass']) in levels,(id,'class mismatch',p['Number'],levels)

                    if p['Scheme']=='Не установлен' and 'ТУ' in row[4]:p['Scheme']='ТУ'
                    p['RegistryStatus']='Подтверждён' if re.fullmatch(r'\d{4}-\d{2}-\d{2}',row[2]) and not re.search(r'приостан|аннулир|прекращ', ' '.join(row),re.I) else 'Приостановлен / не подтверждён'
                else:p['RegistryStatus']='Не найден'
            else:
                row=fsb.get(p['Number']);p['RegistrySourceUrl']=FSB;p['RegistryEdition']='05.11.2026'
                if row:
                    expected='ViPNet Coordinator HW 5' if id=='vipnet' else 'ViPNet CSP' if id=='vip-csp' else 'КриптоПро CSP' if id=='csp' else 'С-Терра Шлюз'
                    assert expected.casefold() in ' '.join(row['Name'].split()).replace('«','').replace('»','').casefold(),(id,row['Name'])
                    dates=re.findall(r'\d{2}\.\d{2}\.\d{4}',row['Dates']);assert len(dates)==2
                    iso=lambda d:'-'.join(reversed(d.split('.')))
                    p.update(RegistryStatus='Подтверждён',RegisteredName=row['Name'].replace('\r','\n'),RegisteredRequirements=row['Requirements'].replace('\r','\n'),Until=iso(dates[1]),ValidFrom=iso(dates[0]),RegistrySha256=row['SourceSha256'])
                else:p['RegistryStatus']='Не найден';p['RegistrySha256']=hashlib.sha256((BASE/'sources/raw/certificate-registers/fsb-list.doc').read_bytes()).hexdigest()
            p['RegistryCheckedOn']='2026-12-07'
            notes.append(p['Authority']+' №'+p['Number']+': '+('срок истёк '+p['Until'] if re.fullmatch(r'\d{4}-\d{2}-\d{2}',p['Until']) and p['Until']<'2026-12-07' else p['RegistryStatus']+'; срок '+p['Until']))
        f['AuditNote']='Сопоставлено с официальной выгрузкой ФСТЭК от 04.12.2026 и выпиской ФСБ от 05.11.2026. '+(' '.join(notes) if notes else 'Сертификат конкретного СЗИ не подтверждён. В подбор не включается.')
        if id=='vip-csp':f['AuditNote']+=' №5651 из новости отсутствует в опубликованной выписке: не включён в подбор. №4702 подтверждён только до 28.12.2026.'
        if id=='dallas':f['AuditNote']+=' Истёкший №2720 не допускает новую поставку 8.0-К; действующий №2945 относится только к 8.0-С.'
        if id=='ug-waf':f['AuditNote']+=' Сертификат №3905 на межсетевой экран UserGate не перенесён автоматически на отдельную карточку UserGate WAF.'
    report=[dict(Id=f['Id'],Certificates=[{k:p.get(k,'') for k in ['Authority','Number','Version','RegistryStatus','Until','RegistryCheckedOn','RegistrySourceUrl','RegistryEdition','RegistrySha256']} for p in f['Profiles']],Result=f['AuditNote']) for f in facts.values()]
    (BASE/'sources/security-solution-certificate-check.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
