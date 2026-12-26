import cv2,numpy as np,sys
i=[cv2.resize(cv2.imread(f'/home/claude/ypsi/shots/{n}.jpg'),(960,540)) for n in sys.argv[1]]
if len(i)%2: i.append(np.zeros_like(i[0]))
cv2.imwrite('/home/claude/ypsi/shots/s.jpg',np.vstack([np.hstack(i[k:k+2]) for k in range(0,len(i),2)]),[1,88])
