import re,subprocess,time,xml.etree.ElementTree as ET
def adb(*args):
    return subprocess.check_output(['adb','shell',*args],text=True).strip()
def tap(label,click=True):
    for i in range(5):
        time.sleep(.5)
        adb('uiautomator','dump','/sdcard/ui.xml')
        root=ET.fromstring(adb('cat','/sdcard/ui.xml'))
        for node in root.iter('node'):
            if label.lower() in node.get('text','').lower() and (label not in ('SAVE','DELETE','REMOVE') or node.get('class')=='android.widget.Button'):
                if click:
                    a,b,c,d=map(int,re.findall(r'\d+',node.attrib['bounds']))
                    adb('input','tap',str((a+c)//2),str((b+d)//2))
                return
    raise AssertionError(label)
app='app.netwatch.companion'
def launch():
    adb('am','start','-W','-n',app+'/.MainActivity')
launch()
tap('Add router profile')
# Use the editable fields directly, independent of screen density.
def fill(hint,value):
    adb('uiautomator','dump','/sdcard/ui.xml')
    root=ET.fromstring(adb('cat','/sdcard/ui.xml'))
    for i,node in enumerate(n for n in root.iter('node') if n.get('class')=='android.widget.EditText'):
        if i==['Project','Router name','Router IP'].index(hint):
            a,b,c,d=map(int,re.findall(r'\d+',node.attrib['bounds']))
            adb('input','tap',str((a+c)//2),str((b+d)//2))
            time.sleep(.4)
            adb('input','text',value)
            return
    raise AssertionError(hint)
fill('Project','Demo')
fill('Router name','OfficeLab')
fill('Router IP','192.0.2.1')
tap('SAVE')
tap('OfficeLab',False)
adb('am','force-stop',app)
launch()
tap('OfficeLab')
tap('DELETE')
tap('REMOVE')
tap('first router',False)
print('Android launch, create, persistence and delete passed')
