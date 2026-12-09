from pathlib import Path
from io import BytesIO
import base64, hashlib, zipfile
root=Path('.github/import')
data=base64.b64decode(''.join(p.read_text().strip() for p in sorted(root.glob('part*.txt'))),validate=True)
assert hashlib.sha256(data).hexdigest() == '04f78920d7021f4c138f1ff784dbb179a2295a09bb7dd2a7eff6d46c0b8f50a3', 'Import checksum mismatch'
with zipfile.ZipFile(BytesIO(data)) as z:
    for name in ['Assets/Scenes/Platformer.unity', 'Assets/Art/Character/Arm.png', 'Assets/Art/Character/Body.png', 'Assets/Art/Character/Face.png', 'Assets/Art/Character/Gun.png', 'Assets/Art/Character/Leg.png', 'Assets/Art/Circle.png', 'Assets/Art/Square.png']:
        target=Path(name)
        target.parent.mkdir(parents=True,exist_ok=True)
        target.write_bytes(z.read(name))
