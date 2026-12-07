"""Conservative, typed certificate facts from the saved manufacturer publications.
Unknown facts stay unknown. This is not a registry-status confirmation.
"""
import json,re,hashlib
from pathlib import Path
BASE=Path(__file__).resolve().parent.parent
manifest=json.loads((BASE/'sources/fetch-requests-solution-audit.json').read_text(encoding='utf-8-sig'))
facts={s['id']:dict(Id=s['id'],CheckedOn='2026-12-07',SourceUrl=s['url'],SourceSha256=s.get('sha256',''),SourceAvailable=s['status']=='downloaded' and s.get('bytes',0)>5000,
    AuditNote='Проверена открытая публикация производителя. Статус в государственном реестре и ограничения конкретной поставки не подтверждены.' if s['status']=='downloaded' and s.get('bytes',0)>5000 else 'Полноту сведений производителя подтвердить не удалось; требуется сертификат и формуляр поставки.',Profiles=[],Platforms=[],EndpointOnly=False) for s in manifest}
def cert(id,number,version,trust=0,protection=0,scheme='Не установлен',families=None,authority='ФСТЭК',crypto=None,until=''):
    facts[id]['Profiles'].append(dict(Number=number,Version=version,TrustLevel=trust,ProtectionClass=protection,Scheme=scheme,Families=families or [],Authority=authority,CryptoClasses=crypto or [],Until=until))
cert('dallas','2720','Dallas Lock 8.0-К',4,5,'СВТ',['access','endpoint'])
cert('dallas','2945','Dallas Lock 8.0-С',2,3,'СВТ',['access','endpoint'])
cert('dallas-vi','3837','СЗИ ВИ Dallas Lock',4,5,'СВТ',['virtual'])
cert('dallas-waf','4863','WAF Dallas Lock',4,4,'МЭ',['web','api'])
cert('drweb','3509','Dr.Web ESS · сертифицированные подсистемы и исполнения',2,2,'САВЗ',['antivirus'])
cert('drweb','5003','Dr.Web ESS TL4 · отдельное изделие',4,4,'САВЗ',['antivirus'])
cert('drweb-mail','3509','Dr.Web Mail Security Suite · в составе сертифицированного ESS',2,2,'САВЗ',['mail'])
cert('kes','4068','KES Windows 12.12.0.522',0,2,'САВЗ',['antivirus'],until='2029-01-22')
facts['kes']['Platforms']=['Windows'];facts['kes']['EndpointOnly']=True
facts['secret-net']['Platforms']=['Windows'];facts['secret-net']['EndpointOnly']=True
facts['secret-net']['AuditNote']='Ссылка каталога на документацию версии 8.5 недоступна при проверке. Не подтверждать сертифицированную поставку по названию семейства; получить документы точной версии. Клиент Secret Net Studio рассчитан на Windows; Secret Net LSP — отдельный продукт.'
cert('vipnet','4831','ViPNet Coordinator HW 5',0,4,'МЭ',['network','intrusion'])
cert('vipnet','СФ/124-5134','ViPNet Coordinator HW 5 · исполнение КС3',families=['crypto'],authority='ФСБ',crypto=['КС3'])
cert('rv-siem','4888','R-Vision SIEM · сертифицированное исполнение',4,scheme='ТУ',families=['audit','incident'])
cert('scaner','2204','Сканер-ВС 7 · сертифицированное исполнение',4,scheme='ТУ',families=['vulnerability'],until='2029-11-13')
cert('rubackup','Уточнить по сертификату','RuBackup · сертифицированное исполнение',4,scheme='Не установлен',families=['availability'])
cert('cyber-storage','5049','Кибер Хранилище 6.0',4,scheme='Не установлен',families=['availability'],until='2031-03-12')
facts['cyber-storage']['AuditNote']+=' Хранилище копий не заменяет систему резервного копирования и восстановления приложений.'
facts['cyber-backup']['AuditNote']='В публикации производителя сертификат №4337 для прежних версий указан до 11.12.2025; новая версия отмечена как продление. Подтверждение новой поставки отсутствует.'
cert('sterra','Сертификаты ФСБ версии 5.0','С-Терра Шлюз / Шлюз DP 5.0',families=['crypto'],authority='ФСБ',crypto=['КС1','КС2','КС3'],until='2027-12-17')
cert('csp','СФ/124-4869','КриптоПро CSP 5.0 R3 · 3-Base',families=['crypto'],authority='ФСБ',crypto=['КС3'],until='2027-05-01')
cert('vip-csp','СФ/124-5651','ViPNet CSP 4.4.8 · исполнения 1–6',families=['crypto'],authority='ФСБ',crypto=['КС1','КС2','КС3'],until='2028-12-31')
facts['vip-csp']['AuditNote']+=' Обнаружена новая публикация сертификата №СФ/124-5651 от 30.11.2026; прежний номер №СФ/124-4702 не использовать для новой поставки без проверки. КС2/КС3 требуют соответствующего исполнения, СЗИ МДЗ и иных условий формуляра.'
cert('luntry','5116','Luntry Certified 1.0c',4,scheme='Не установлен',families=['containers'])
cert('kcs','5122','Kaspersky Container Security 2.2.2.0',4,4,'САВЗ',['containers'],until='2031-10-23')
cert('garda-waf','5066','Гарда WAF · сертифицированное исполнение',4,4,'МЭ',['web','api'])
cert('garda-db','Уточнить по сертификату','Гарда DBF · сертифицированное исполнение',4,scheme='Не установлен',families=['database'])
cert('red-db','2729','РЕД База Данных 3.0 / 5.0 · сверить исполнение',4,4,'СУБД',['database'],until='2028-10-08')
cert('safe-mobile','4845','UEM SafeMobile · сертифицированное исполнение',4,scheme='Не установлен',families=['mobile'])
cert('aurora-center','4203','Аврора Центр · сертифицированное исполнение',4,scheme='ТУ',families=['mobile'],until='2029-12-30')
facts['aurora-center']['AuditNote']+=' Сертификат ОС Аврора №4220 не является сертификатом Аврора Центр.'
cert('garda-ddos','Уточнить по сертификату','Гарда Anti-DDoS · новая сертифицированная версия',4,4,'Защита от отказа в обслуживании',['dos'])
cert('kics','4027','KICS for Networks 4.3.0.231',0,4,'СОВ',['iot'])
cert('ksmg','3864','KSMG 3.1.0.9599 · appliance',0,4,'САВЗ',['mail'])
for id in ['siem','vm']:
    facts[id]['AuditNote']+=' Сертификация относится к конкретному исполнению изделия MaxPatrol. Публикация общего семейства не заменяет документы SIEM / VM; прежний №3734 в карточке SIEM не подтверждает актуальную поставку.'
for id in ['ptnad','ptisim','vgate','redcheck','usergate','ug-siem','ug-waf']:
    facts[id]['AuditNote']+=' Без подтверждённых класса, уровня доверия, срока и точного исполнения автоматически подходящим не считается.'
facts['kcs']['AdditionalSourceUrls']=['https://www.kaspersky.ru/about/press-releases/kaspersky-container-security-uspeshno-proshyol-sertifikaciyu-fstek']
facts['kcs']['AuditNote']+=' Сертификация №5122 подтверждает САВЗ типа Б4 и УД4; покрытие иных функций защиты контейнеров проверяется отдельно по формуляру.'
import runpy
runpy.run_path(str(BASE/'tools/enrich-certificate-registers.py'))['enrich'](facts)
out=BASE/'Kii.Desktop/ReferenceData/security-solution-audit.json'
out.write_text(json.dumps(dict(Version='2026.12.07.2',ReviewedOn='2026-12-07',RegistersReviewed=True,Products=list(facts.values())),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('Audited products:',len(facts),'typed certificate variants:',sum(len(v['Profiles']) for v in facts.values()))
