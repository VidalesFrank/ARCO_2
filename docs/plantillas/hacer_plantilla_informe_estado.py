# Convierte Prueba_Reporte.docx en la plantilla de ARCO: mismo formato, textos -> marcadores.
import sys, re, zipfile, xml.etree.ElementTree as ET
src, dst = sys.argv[1], sys.argv[2]
zin = zipfile.ZipFile(src)
x = zin.read('word/document.xml').decode('utf8')

def enclosing(s, i, open_pat, close_tag):
    # inicio del elemento que contiene i (sin anidamiento del mismo tipo entre medio)
    a = max(s.rfind(o, 0, i) for o in open_pat)
    b = s.find(close_tag, i) + len(close_tag)
    return a, b

def anchor(s, text, start=0):
    # el texto puede estar partido en varias corridas: se admite marcado entre caracteres
    pat = '(?:<[^>]+>)*'.join(re.escape(c) for c in text)
    m = re.compile(pat).search(s, start)
    assert m, text
    return m.start()

def run_rpr(xml):
    m = re.search(r'<w:r(?: [^>]*)?><w:rPr>(.*?)</w:rPr>', xml, re.S)
    if not m: m = re.search(r'<w:pPr>.*?<w:rPr>(.*?)</w:rPr>', xml, re.S)
    return '<w:rPr>' + m.group(1) + '</w:rPr>' if m else ''

def cell_marker(s, text, marker):
    i = anchor(s, text)
    a, b = enclosing(s, i, ['<w:tc>'], '</w:tc>')
    cell = s[a:b]
    tcpr = re.search(r'<w:tcPr>.*?</w:tcPr>', cell, re.S).group()
    ppr = re.search(r'<w:pPr>.*?</w:pPr>', cell, re.S)
    ppr = ppr.group() if ppr else ''
    rpr = re.search(r'<w:r(?: [^>]*)?><w:rPr>(.*?)</w:rPr>', cell, re.S)
    rpr = '<w:rPr>' + rpr.group(1) + '</w:rPr>' if rpr else ''
    new = f'<w:tc>{tcpr}<w:p>{ppr}<w:r>{rpr}<w:t xml:space="preserve">{marker}</w:t></w:r></w:p></w:tc>'
    return s[:a] + new + s[b:]

def para_marker(s, text, marker):
    i = anchor(s, text)
    a = max(s.rfind('<w:p ', 0, i), s.rfind('<w:p>', 0, i))
    b = s.find('</w:p>', i) + len('</w:p>')
    p = s[a:b]
    ppr = re.search(r'<w:pPr>.*?</w:pPr>', p, re.S)
    ppr = ppr.group() if ppr else ''
    rpr = re.search(r'<w:r(?: [^>]*)?><w:rPr>(.*?)</w:rPr>', p, re.S)
    rpr = '<w:rPr>' + rpr.group(1) + '</w:rPr>' if rpr else ''
    return s[:a] + f'<w:p>{ppr}<w:r>{rpr}<w:t xml:space="preserve">{marker}</w:t></w:r></w:p>' + s[b:]

def para_delete(s, text):
    i = anchor(s, text)
    a = max(s.rfind('<w:p ', 0, i), s.rfind('<w:p>', 0, i))
    b = s.find('</w:p>', i) + len('</w:p>')
    return s[:a] + s[b:]

# --- Información general
x = cell_marker(x, 'Ricardo Le', '{Revisado_Por}')
x = x.replace('<w:t>ELABORADOR POR</w:t>', '<w:t>ELABORADO POR</w:t>')  # errata del original

# --- Casillas: contenido canónico del cuadro de texto con marcador
def checkbox_rows(s, header_text, prefix, n=4):
    t0 = anchor(s, header_text)
    tbl_a = s.find('<w:tbl>', t0)
    tbl_b = s.find('</w:tbl>', tbl_a)
    tbl = s[tbl_a:tbl_b]
    rows = re.findall(r'<w:tr[ >].*?</w:tr>', tbl, re.S)
    out = tbl
    for k, row in enumerate(rows[1:n+1], start=1):
        cells = re.findall(r'<w:tc>.*?</w:tc>', row, re.S)
        # col 0: nombre del ítem
        c0 = cells[0]
        ppr = re.search(r'<w:pPr>.*?</w:pPr>', c0, re.S); ppr = ppr.group() if ppr else ''
        rpr = run_rpr(c0)
        tcpr = re.search(r'<w:tcPr>.*?</w:tcPr>', c0, re.S).group()
        n0 = f'<w:tc>{tcpr}<w:p>{ppr}<w:r>{rpr}<w:t xml:space="preserve">{{{prefix}_Item{k}}}</w:t></w:r></w:p></w:tc>'
        # col 1: casilla -> el cuadro de texto lleva {prefix_Chk k} en Wingdings 2
        c1 = cells[1]
        run = ('<w:r><w:rPr><w:rFonts w:ascii="Wingdings 2" w:hAnsi="Wingdings 2"/><w:sz w:val="36"/>'
               '<w:szCs w:val="36"/><w:lang w:val="es-CO"/></w:rPr><w:t>{%s_Chk%d}</w:t></w:r>' % (prefix, k))
        ptxt = ('<w:p><w:pPr><w:spacing w:before="0" w:after="0"/><w:jc w:val="center"/></w:pPr>' + run + '</w:p>')
        n1 = re.sub(r'<w:txbxContent>.*?</w:txbxContent>', '<w:txbxContent>' + ptxt + '</w:txbxContent>', c1, flags=re.S)
        # col 2: observaciones
        c2 = cells[2]
        ppr = re.search(r'<w:pPr>.*?</w:pPr>', c2, re.S); ppr = ppr.group() if ppr else ''
        rpr = run_rpr(c2)
        tcpr = re.search(r'<w:tcPr>.*?</w:tcPr>', c2, re.S).group()
        n2 = f'<w:tc>{tcpr}<w:p>{ppr}<w:r>{rpr}<w:t xml:space="preserve">{{{prefix}_Obs{k}}}</w:t></w:r></w:p></w:tc>'
        newrow = row.replace(c0, n0, 1).replace(c1, n1, 1).replace(c2, n2, 1)
        out = out.replace(row, newrow, 1)
    return s[:tbl_a] + out + s[tbl_b:]

x = checkbox_rows(x, 'informaci\u00f3n recibida', 'Recibida')
x = checkbox_rows(x, 'detalles de avance', 'Avance')

# --- Análisis conceptual
x = cell_marker(x, 'El proyecto presenta una buena densidad', '{Obs_Densidad}')
x = cell_marker(x, 'Con base en el perfil de derivas', '{Obs_Derivas}')
x = cell_marker(x, 'Los niveles de carga axial t', '{Obs_ALR}')

# --- Anexos
x = para_marker(x, 'Se definieron los muros representativos', '{Texto_Protagonicos}')
x = cell_marker(x, 'En t\u00e9rminos generales, se observ', '{Obs_Espesores}')
x = cell_marker(x, 'En general, la carga axial m', '{Obs_ResumenALR}')
x = cell_marker(x, 'Se ha determinado que la estructura', '{Obs_FactorForma}')

# --- Recomendaciones
x = para_marker(x, 'La concepci\u00f3n estructural es adecuada', '{Intro_Recomendaciones}')
x = para_marker(x, 'En general los muros presentan un espesor', '{Recomendaciones}')
x = para_delete(x, 'La mayor\u00eda de los muros protag')
x = para_delete(x, 'Se sugiere aumentar el espesor')
# párrafo vacío con viñeta que quedaba entre las dos
i = x.find('{Recomendaciones}')
j = x.find('</w:p>', i) + 6
m = re.match(r'<w:p [^>]*>(?:(?!</w:p>).)*?<w:numPr>(?:(?!</w:p>).)*?</w:p>', x[j:], re.S)
if m and not re.search(r'<w:t[ >]', m.group()):
    x = x[:j] + x[j+m.end():]

# --- Anexo nuevo: ALR de todos los muros (después de la Figura 4)
def para_span(s, text):
    i = anchor(s, text)
    a = max(s.rfind('<w:p ', 0, i), s.rfind('<w:p>', 0, i))
    return a, s.find('</w:p>', i) + len('</w:p>')
def limpiar(p):
    return re.sub(r' w14:(paraId|textId)="[^"]*"', '', p)
a, b = para_span(x, 'Variación de espesor en altura')
cap = limpiar(x[a:b])
ia, ib = para_span(x, 'Determinación de los muros protag')
item = limpiar(x[ia:ib]).replace('Determinación de los muros protagónicos del edificio',
                                 'Relación de carga axial (ALR) de todos los muros')
ga, gb = para_span(x, '{Grafico_EspesorMurosAltura}')
img = limpiar(x[ga:gb]).replace('{Grafico_EspesorMurosAltura}', '{Grafico_ALR_Todos}')
cap5 = cap.replace('<w:t>4</w:t>', '<w:t>5</w:t>').replace(
    'Variación de espesor en altura de los muros protagónicos del proyecto.',
    'Relación de carga axial (ALR) de todos los muros: envolvente (barra) y gravitacional (barra interior oscura).')
assert '<w:t>5</w:t>' in cap5 and 'todos los muros' in cap5
# El título y la figura no se separan de página (antes el título quedaba huérfano al pie).
keep = lambda p: p.replace('<w:pPr>', '<w:pPr><w:keepNext/>', 1)
x = x[:b] + '<w:p/>' + keep(item) + keep(img) + cap5 + x[b:]

# --- Las filas de las tablas no se parten entre páginas (dejaba un "BL" huérfano al pie)
x = x.replace('<w:trPr>', '<w:trPr><w:cantSplit/>')

# --- Cuadro de texto "BL" suelto: rótulo de la figura de ejemplo, que flotaba sobre la de ARCO
i = x.find('name="Cuadro de texto 2"', x.find('gravitacional (barra interior oscura)'))
assert i > 0
a = x.rfind('<mc:AlternateContent>', 0, i)
b = x.find('</mc:AlternateContent>', i) + len('</mc:AlternateContent>')
assert re.sub(r'<[^>]+>', '', x[a:b]).replace('BL', '').strip().strip('-0123456789') == '', x[a:b]
x = x[:a] + x[b:]

# --- En texto justificado, Word estira la línea que termina en salto manual (observaciones de varias líneas)
aj = zin.read('word/settings.xml').decode('utf8')
assert '<w:compat>' in aj
aj = aj.replace('<w:compat>', '<w:compat><w:doNotExpandShiftReturn/>', 1)

# --- Paréntesis que faltaba en la definición del ALR: (ALR = N/(f'c·Ag))
i = x.index('(ALR = N/(')
j = x.index('<w:t>)</w:t>', i)
assert j - i < 2500
x = x[:j] + '<w:t>))</w:t>' + x[j + len('<w:t>)</w:t>'):]

ET.fromstring(x.encode('utf8'))  # XML válido
zout = zipfile.ZipFile(dst, 'w', zipfile.ZIP_DEFLATED)
for it in zin.infolist():
    data = zin.read(it.filename)
    if it.filename == 'word/document.xml': data = x.encode('utf8')
    if it.filename == 'word/settings.xml': data = aj.encode('utf8')
    zout.writestr(it, data)
zout.close()
print('ok', re.findall(r'\{[A-Za-z_0-9]+\}', re.sub(r'<[^>]+>', '', x)))
