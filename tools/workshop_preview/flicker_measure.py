"""How much the picture jitters from frame to frame: the second difference in time (a pixel that goes up and
straight back down scores high, one that drifts smoothly scores about nothing), per pixel, over a run of
frames. Prints the totals for each folder given and saves a map of where it is, and one frame for reference."""
import sys, glob
import numpy as np
from PIL import Image

out = sys.argv[1]
first, last = int(sys.argv[2]), int(sys.argv[3])
for folder in sys.argv[4:]:
    files = sorted(glob.glob(folder + '/f*.png'))[first:last]
    frames = np.stack([np.asarray(Image.open(f).convert('RGB')).astype(np.int16) for f in files])
    second = np.abs(frames[2:] - 2 * frames[1:-1] + frames[:-2]).sum(-1)  # t, y, x
    first_diff = np.abs(frames[1:] - frames[:-1]).sum(-1)
    jitter = second.mean(0)
    name = folder.rstrip('/\\').replace('\\', '/').split('/')[-1]
    print(name, 'frames', len(files), 'mean jitter', round(float(jitter.mean()), 4), 'max', int(second.max()),
          'pixels jittering >30 on average', int((jitter > 30).sum()),
          'mean motion', round(float(first_diff.mean()), 4))
    # Per frame: how many pixels jump by a lot against both neighbours (a one-frame blip).
    blips = (second > 150).reshape(second.shape[0], -1).sum(1)
    print('  blip pixels per frame: min', int(blips.min()), 'median', int(np.median(blips)), 'max', int(blips.max()))
    Image.fromarray(np.clip(jitter * 4, 0, 255).astype(np.uint8)).save(f'{out}/{name}_jitter.png')
    Image.fromarray(frames[len(frames) // 2].astype(np.uint8)).save(f'{out}/{name}_frame.png')
