from PIL import Image
from pathlib import Path
src = Path("docs/shots")
out = Path("site/assets")
names = ["dashboard","atlas","atlas-quiz-feedback","practice","library","ear-feedback","rhythm-running","chords","plan","profile","mobile-dashboard","mobile-atlas","mobile-practice","mobile-ear"]
for name in names:
    im = Image.open(src / f"{name}.png").convert("RGB")
    im.save(out / f"{name}.webp", "WEBP", quality=86, method=6)
    print(name, (out / f"{name}.webp").stat().st_size)
