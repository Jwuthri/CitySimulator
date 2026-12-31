"""Calibrate local Post St survey inputs for union_blender.py finish.

Run with MODEL set to the local study directory and five local page asset
manifests as arguments. No requests or consumer credentials are needed.
"""
import os, sys
from pathlib import Path
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from post.survey import camera, wall, panorama as read_view

def panorama(ids,scale=1):
    return read_view([sys.argv[i+1] for i in ids],scale)

# Local camera coordinates in each gnomonic projection, top left first.
# 355 Post (street and high angle), Saks, east of 340 Post, 355 Post detail.
front=camera(panorama([0,1]),1840,420,650,1610)
west=camera(panorama([2]),1860,220,660,775)
east=camera(panorama([3]),1510,450,720,805)
ground=camera(panorama([4],2),1840,840,630,430)
textures=dict(
 tiffany=wall(ground,1280,448,[(1,104),(1283,32),(13,553),(1302,542)]),
 upper=wall(front,1024,1536,[(310,533),(913,468),(335,1446),(975,1411)]),
 saks=wall(west,1600,1040,[(222,247),(1125,-42),(270,816),(1135,810)]),
 arches=wall(front,576,816,[(967,1165),(1292,1139),(994,1664),(1341,1660)]),
 garage=wall(east,352,856,[(685,408),(854,333),(705,854),(883,865)]),
)

for key,t in textures.items():
    if (t.max(axis=2)==0).mean()>.03:
        raise ValueError(f"Missing source coverage for {key}")
dest=Path(os.environ['MODEL'])/'post-street.npz'
np.savez(dest,**textures)

