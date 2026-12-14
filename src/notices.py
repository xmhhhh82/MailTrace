from pathlib import Path
import zipfile,xml.etree.ElementTree as et
with open('组件来源.txt','w',encoding='utf-8-sig') as out:
 for file in sorted(Path('build').glob('*.*.nupkg')):
  with zipfile.ZipFile(file) as z:
   a=et.fromstring(z.read(next(n for n in z.namelist() if n.endswith('.nuspec'))))
   for e in a.iter():e.tag=e.tag.split('}')[-1]
   root=a.find('metadata')
   def get(tag):return root.findtext(tag) or ''
   print(get('id'),get('version'),get('authors'),get('copyright'),get('license'),get('licenseUrl'),get('projectUrl'),'https://www.nuget.org/packages/'+get('id')+'/'+get('version'),file,sep='\n',file=out)
   print(file=out)
 print('cloudflared 2026.12.0\nCloudflare, Inc.\nhttps://github.com/cloudflare/cloudflared/releases/tag/2026.12.0\nhttps://github.com/cloudflare/cloudflared/blob/2026.12.0/LICENSE',file=out)
