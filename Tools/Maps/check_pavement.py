"""Model pavement interpolation on long at-grade streets, alongside HillFlight.

Run from the project root using the map tools environment. Samples both strips
on both sides before intersection trimming. This estimates longitudinal error
against the elevation grid. Use the player to check miters, tunnel cuts,
cross-slope, actual mesh placement and the objects standing on the sidewalk.
"""
import numpy as np
from scipy.ndimage import map_coordinates

from regions import out, regions
from street_fit import streets


def profiles(city):
    segments = []
    for line, _, width in streets((out / f'{city}.city').read_bytes()):
        if width <= 5:
            continue
        p = np.asarray(line.coords)
        segments.append(np.column_stack((p[:-1], p[1:], np.full(len(p)-1, width))))
    roads = np.concatenate(segments)
    length = np.linalg.norm(roads[:, 2:4] - roads[:, :2], axis=1)
    roads = roads[length >= 14]
    length = length[length >= 14]
    delta = roads[:, 2:4] - roads[:, :2]
    normal = delta[:, ::-1] * [1, -1] / length[:, None]
    count = np.ceil(length / 2).astype(int)
    index = np.repeat(np.arange(len(length)), count)
    part = np.arange(len(index)) - (np.cumsum(count) - count)[index]
    step = delta[index] / count[index, None]
    origin = roads[index, :2] + part[:, None] * step
    for offset in (.67, 1.96):
        side = normal[index] * (roads[index, 4:5] / 2 + offset)
        for sign in (-1, 1):
            yield len(roads), origin + sign * side, step


def errors(grid, start, step):
    def height(p):
        # Match CityGrade.Sample's texel centers and clamped bilinear sampler.
        return map_coordinates(grid, ((p[:, ::-1] + 4) / 8).T, mode='nearest', order=1)

    for depth in range(5):
        a, b = height(start), height(start + step)
        middle = np.abs((a+b)*.5 - height(start + step*.5))
        split = (middle > .015) & (depth < 4)
        # Verify quarter points independently of the runtime midpoint decision.
        worst = middle.copy()
        for t in (.25, .75):
            worst = np.maximum(worst, np.abs(a*(1-t) + b*t - height(start + step*t)))
        yield worst[~split]
        if not split.any():
            break
        half = step[split] * .5
        start = np.concatenate((start[split], start[split] + half))
        step = np.concatenate((half, half))


def check(city):
    grid = np.fromfile(out / f'Grades{city}.bin', '<u2').reshape(1024, 1024) * .01
    samples = []
    for count, start, step in profiles(city):
        samples.extend(errors(grid, start, step))
    values = np.concatenate(samples)
    print(f'{regions[city][0]:15} {count:6} roads   p99 {np.percentile(values,99)*100:.2f} cm'
          f'   worst {values.max()*100:.2f} cm')
    assert values.max() < .05, city


if __name__ == '__main__':
    for key in range(5, 12):
        check(key)
