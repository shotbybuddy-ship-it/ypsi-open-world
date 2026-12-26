# Downloads public map layers for one area from SEMCOG (Southeast Michigan Council of Governments).
import json,subprocess,sys,urllib.parse,os
B=[-83.6275,42.2365,-83.6015,42.2535]; ROOT='https://gis.semcog.org/server/rest/services/Hosted/'
L=dict(buildings='Buildings_2024',roads='Roads_2022',walks='Sidewalks_and_Crosswalks',rail='Rail',water='NHDArea_RegionPlus',river='Major_Rivers',parks='Parks',park_attr='Parks_Local_and_School',land='Land_Use_2020',pave='Pavement_Condition',trails='Regional_Trails_and_Trail_Routes_View',bridges='Bridge_Condition',nodes='Intersections',points='Building_Points',ent='Park_Entrances',canopy='tree_canopy_by_block')
def get(u):
    r=subprocess.run(['curl','-sS','-m','90',u],capture_output=True,text=True); 
    try: return json.loads(r.stdout)
    except Exception: return dict(error=(r.stderr or r.stdout)[:200])
os.makedirs('raw',exist_ok=True)
for k,s in L.items():
    m=get(ROOT+s+'/FeatureServer?f=json'); ids=[l['id'] for l in m.get('layers',[])]
    for i in ids[:3]:
        out=[]; off=0; err=None
        while True:
            q=dict(where='1=1',geometry=','.join(map(str,B)),geometryType='esriGeometryEnvelope',inSR=4326,spatialRel='esriSpatialRelIntersects',outFields='*',outSR=4326,f='geojson',resultOffset=off,resultRecordCount=1000)
            d=get(f'{ROOT}{s}/FeatureServer/{i}/query?'+urllib.parse.urlencode(q)); f=d.get('features')
            if f is None: err=str(d)[:200]; break
            out+=f; off+=len(f)
            if len(f)<1000 : break
        n=k if i==ids[0] else f'{k}_{i}'; json.dump(dict(type='FeatureCollection',features=out),open(f'raw/{n}.geojson','w')); g=out[0]['geometry']['type'] if out and out[0].get('geometry') else '-'
        print(n,len(out),g,err or '',{a:b for a,b in list((out[0]['properties'] if out else {}).items())[:26]})
    if not ids: print(k,'no layers',str(m)[:120])
