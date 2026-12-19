"""Run against a fresh disposable container, with no ports or media mounts."""
from pathlib import Path
import atexit
import json
import secrets
import subprocess
import time

name = 'pinyin-test-' + secrets.token_hex(5)
image = 'jellyfin/jellyfin:12.4'
build = Path(__file__).resolve().parents[1] / 'src/bin/Release/net10.0'
subprocess.run(['docker', 'run', '--name', name, '--rm', '--network', 'none',
                '-d', '--entrypoint', 'sh', image, '-c',
                'until test -f /tmp/ready; do sleep 1; done; exec /jellyfin/jellyfin'], check=True)
atexit.register(subprocess.run, ['docker', 'stop', name])
cmd = ['docker', 'exec', '-i', name]
def run(*args,data=b''):
 return subprocess.check_output(cmd+list(args),input=data,timeout=50)
auth='MediaBrowser Client="PinyinTest", Device="Test", DeviceId="isolated-test", Version="1.0"'
def api(path,body=None,html=False):
 cfg=['header = '+json.dumps('Authorization: '+auth)]
 if body is not None:
  cfg+=['header = "Content-Type: application/json"', 'data = '+json.dumps(json.dumps(body,ensure_ascii=False),ensure_ascii=False)]
 res=run('curl','-sS','--max-time','40','-K','-','-w','\\n%{http_code}','http://127.0.0.1:8096/'+path,data=('\n'.join(cfg)+'\n').encode())
 b,status=res.rsplit(b'\n',1)
 if int(status)>=300:raise ValueError(path,status)
 return b if html else json.loads(b) if b else None

directory = '/config/plugins/Pinyin'
run('mkdir', '-p', directory)
for dll in ['Jellyfin.Plugin.Pinyin.dll', 'ToolGood.Words.Pinyin.dll']:
    subprocess.run(['docker', 'cp', str(build / dll), name + ':' + directory + '/'], check=True)
run('touch', '/tmp/ready')
for attempt in range(60):
    if subprocess.run(cmd+['curl','-s','http://127.0.0.1:8096/health'], capture_output=True).stdout == b'Healthy':
        break
    time.sleep(2)
else:
    raise TimeoutError("Jellyfin startup")
api('Startup/User')
pwd = secrets.token_hex(16)
api('Startup/User',{'Name':'Trial','Password':pwd})
api('Startup/Complete',{})
auth+=', Token="'+api('Users/AuthenticateByName',{'Username':'Trial','Pw':pwd})['AccessToken']+'"'
print('signed in to isolated instance')
pid='dadb48a3-a8eb-4cde-a09c-e65cf16ef507'
url='Plugins/'+pid+'/Configuration'
print('plugin',[(v['Name'],v['Status']) for v in api('Plugins') if v['Name']=='Pinyin'])
cfg=api(url)
print('config',cfg)
page=api('web/ConfigurationPage?name=Pinyin',html=True)
print('settings page',len(page))
assert b'pinyinSettings' in page
def task(key):
 t=next(v for v in api('ScheduledTasks') if v['Key']==key)
 path='ScheduledTasks/'+t['Id']
 while t['State']!='Idle':time.sleep(1);t=api(path)
 prev=t.get('LastExecutionResult',{}).get('EndTimeUtc')
 api('ScheduledTasks/Running/'+t['Id'],{})
 for i in range(90):
  time.sleep(1)
  t=api(path)
  if t['State']=='Idle' and t.get('LastExecutionResult',{}).get('EndTimeUtc')!=prev:
   print(key,t['LastExecutionResult']['Status'])
   assert t['LastExecutionResult']['Status']=='Completed'
   return
 raise TimeoutError(key)
def movies():
 return api('Items?Recursive=true&IncludeItemTypes=Movie&Fields=SortName,Path')['Items']
def get(i):
 return api('Items/'+i)
def update(i,**kw):
 v=get(i);v.update(kw);api('Items/'+i,v)
libs=api('Library/VirtualFolders')
if not libs:
 run('sh','-ec',"""mkdir -p /fixture/a /fixture/b
 /usr/lib/jellyfin-ffmpeg/ffmpeg -nostdin -v error -f lavfi -i color=black:s=64x64:d=1 -c:v mpeg4 /tmp/test.mp4
 for x in a/重庆森林 a/流浪地球 b/中国; do cp /tmp/test.mp4 "/fixture/$x.mp4"; printf '<movie><title>%s</title></movie>' "${x#*/}" > "/fixture/$x.nfo"; done""")
 for n in 'ab':
  api('Library/VirtualFolders?name='+n+'&collectionType=movies&paths=/fixture/'+n,{'LibraryOptions':{'EnableInternetProviders':False,'EnableRealtimeMonitor':False,'TypeOptions':[{'Type':'Movie','MetadataFetchers':[],'ImageFetchers':[]}]}})
 libs=api('Library/VirtualFolders')
print([(x['Name'],x.get('ItemId')) for x in libs])
lib=next(x['ItemId'] for x in libs if x['Name']=='a')
cfg.update(Enabled=True,Automatic=True,Libraries=[lib],Initials=False,Dictionary='重庆=chong qing')
api(url,cfg)
task('RefreshLibrary')
print('movies',[(x['Name'],x.get('ForcedSortName')) for x in movies()])
time.sleep(10)
entries={v['Name']:v['Id'] for v in movies()}
def check(name,expected):
 v=get(entries[name]);print(name,v.get('Name'),v.get('ForcedSortName'));assert (v.get('ForcedSortName') or '')==expected
check('重庆森林','chongqingsenlin');check('流浪地球','liulangdiqiu');check('中国','')
update(entries['流浪地球'],ForcedSortName='manual')
update(entries['重庆森林'],Name='重庆故事')
time.sleep(9)
check('重庆森林','chongqinggushi')
check('流浪地球','manual')
cfg['Initials']=True;api(url,cfg)
task('PinyinFill');check('重庆森林','chongqinggushi')
task('PinyinRebuild');check('重庆森林','cqgs');check('流浪地球','manual')
task('PinyinRestore');check('重庆森林','');check('流浪地球','manual')
assert api(url)['Enabled']==False
print('PASS')
