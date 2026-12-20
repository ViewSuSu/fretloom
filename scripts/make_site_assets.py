from PIL import Image
from pathlib import Path
src = Path("docs/shots")
out = Path("site/assets")
names = ["dashboard","atlas","atlas-quiz-feedback","practice","library","ear-feedback","rhythm-running","chords","plan","profile","caged","caged-quiz","licks","transpose","transpose-answered","practice-fullneck","practice-caged","mobile-dashboard","mobile-atlas","mobile-practice","mobile-ear","mobile-caged","mobile-licks","mobile-rhythm"]
for name in names:
    im = Image.open(src / f"{name}.png").convert("RGB")
    im.save(out / f"{name}.webp", "WEBP", quality=86, method=6)
    print(name, (out / f"{name}.webp").stat().st_size)
