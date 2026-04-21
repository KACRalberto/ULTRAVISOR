import sys
import json
import base64
import numpy as np
import cv2
from scipy import ndimage as ndi
from skimage import morphology

def main():
    input_data = sys.stdin.read()
    if not input_data: return
        
    data = json.loads(input_data)
    base64_str = data['image']
    erosion_val = data.get('ero', 0)
    suavizado_val = data.get('sua', 5)
    box = data.get('box')

    # 1. Decodificar imagen
    img_data = base64.b64decode(base64_str)
    np_arr = np.frombuffer(img_data, np.uint8)
    img_full = cv2.imdecode(np_arr, cv2.IMREAD_GRAYSCALE)
    h_img, w_img = img_full.shape

    # 2. DEFINIR LA CAJA CON MARGEN DE RESPIRACIÓN
    # GrabCut NECESITA ver algo de fondo para saber qué textura eliminar.
    if box:
        pad = 15 # ¡El oxígeno de la IA!
        bx, by, bw, bh = int(box['x']), int(box['y']), int(box['w']), int(box['h'])
        x = max(0, bx - pad)
        y = max(0, by - pad)
        w = min(w_img - x, bw + (pad * 2))
        h = min(h_img - y, bh + (pad * 2))
        rect = (x, y, w, h)
    else:
        mx, my = int(w_img * 0.05), int(h_img * 0.05)
        rect = (mx, my, w_img - mx*2, h_img - my*2)

    if rect[2] <= 0 or rect[3] <= 0:
        print("[]")
        return

    # 3. PREPARAR GRABCUT
    img_color = cv2.cvtColor(img_full, cv2.COLOR_GRAY2BGR)
    mask = np.zeros((h_img, w_img), np.uint8)
    bgdModel = np.zeros((1, 65), np.float64)
    fgdModel = np.zeros((1, 65), np.float64)

    # 4. EJECUTAR GRABCUT EN LA IMAGEN COMPLETA, PERO DENTRO DEL RECT
    try:
        cv2.grabCut(img_color, mask, rect, bgdModel, fgdModel, 5, cv2.GC_INIT_WITH_RECT)
    except Exception:
        pass

    binary = np.where((mask == 2) | (mask == 0), 0, 1).astype(bool)

    # 5. LIMPIEZA ANTIMANCHAS
    binary = ndi.binary_fill_holes(binary)
    min_pixels = int((h_img * w_img) * 0.01)
    binary = morphology.remove_small_objects(binary, min_size=min_pixels)

    mask_uint8 = (binary * 255).astype(np.uint8)

    if erosion_val > 0:
        kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (erosion_val * 2, erosion_val * 2))
        mask_uint8 = cv2.erode(mask_uint8, kernel, iterations=1)

    contours, _ = cv2.findContours(mask_uint8, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)

    poligonos = []
    if contours:
        contours = sorted(contours, key=cv2.contourArea, reverse=True)
        c = contours[0]

        epsilon = (suavizado_val * 0.0002) * cv2.arcLength(c, True)
        approx = cv2.approxPolyDP(c, epsilon, True)

        puntos = [{"X": int(pt[0][0]), "Y": int(pt[0][1])} for pt in approx]
        if len(puntos) >= 3: poligonos.append(puntos)

    print(json.dumps(poligonos))

if __name__ == "__main__":
    main()