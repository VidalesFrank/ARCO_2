Public Module Diagrama_Interaccion_Rectangular

    'Public Sub Diagrama_Interaccion(ByVal B As Single, ByVal H As Single, ByVal Lista_Refuerzo As List(Of Tramo_Columna.Detalles_Refuerzo_Longitudinal),
    '                                     ByVal fc As Single, ByVal fy As Single, ByVal Es As Single, ByVal Angulo As Single)

    '    Dim Punto_1 As PointF : Punto_1.X = -B / 2 : Punto_1.Y = H / 2
    '    Dim Punto_2 As PointF : Punto_2.X = B / 2 : Punto_2.Y = H / 2
    '    Dim Punto_3 As PointF : Punto_3.X = B / 2 : Punto_3.Y = -H / 2
    '    Dim Punto_4 As PointF : Punto_4.X = -B / 2 : Punto_4.Y = -H / 2

    '    Dim Lista_Vertices As New List(Of PointF) : Lista_Vertices.Add(Punto_1) : Lista_Vertices.Add(Punto_2) : Lista_Vertices.Add(Punto_3) : Lista_Vertices.Add(Punto_4)
    '    Dim Lista_Vertices_Rotados As New List(Of PointF)
    '    Dim Y_max As Single : Dim Y_min As Single : Dim X_max As Single : Dim X_min As Single

    '    Dim Lista_Refuerzo_Rotados As New List(Of PointF)

    '    Dim d As Single '---- Minima coordenada Y

    '    Lista_Refuerzo_Rotados.Clear()

    '    For i = 0 To Lista_Refuerzo.Count - 1
    '        Dim Rotacion = Rotacion_Coordenadas(Lista_Refuerzo(i).Coordenada_X, Lista_Refuerzo(i).Coordenada_Y, Angulo * Math.PI / 180)
    '        Dim Punto As PointF
    '        Punto.X = Rotacion(0)
    '        Punto.Y = Rotacion(1)
    '        If Punto.Y < d Then
    '            d = Punto.Y
    '        End If
    '        Lista_Refuerzo_Rotados.Add(Punto)
    '    Next

    '    Lista_Vertices_Rotados.Clear()

    '    For i = 0 To 3
    '        Dim Rotacion = Rotacion_Coordenadas(Lista_Vertices(i).X, Lista_Vertices(i).Y, Angulo * Math.PI / 180)
    '        Dim Punto As PointF
    '        Punto.X = Rotacion(0)
    '        Punto.Y = Rotacion(1)
    '        If Punto.Y > Y_max Then
    '            Y_max = Punto.Y
    '        End If
    '        If Punto.Y < Y_min Then
    '            Y_min = Punto.Y
    '        End If
    '        If Punto.X > X_max Then
    '            X_max = Punto.X
    '        End If
    '        If Punto.X < X_min Then
    '            X_min = Punto.X
    '        End If
    '        Lista_Vertices_Rotados.Add(Punto)
    '    Next

    '    Dim Area = Area_Coordenadas(Lista_Vertices_Rotados)
    '    Dim X_g As Single = Area(2) / Area(0)
    '    Dim Y_g As Single = Area(1) / Area(0)
    '    '---- Cálculo del Centro Plastico ----------
    '    Dim Fuerza_Concreto As Single = 0.85 * fc * Area(0) * 1000
    '    Dim Fuerza_Refuerzo As Single = Lista_Refuerzo.Sum(Function(p) p.Asb) * (fy - 0.85 * fc) / 1000

    '    Dim M_X As Single : Dim M_Y As Single

    '    For i = 0 To Lista_Refuerzo.Count - 1
    '        Dim d_x As Single = Lista_Refuerzo(i).Coordenada_X - X_g
    '        Dim d_y As Single = Lista_Refuerzo(i).Coordenada_Y - Y_g

    '        M_X += (Lista_Refuerzo(i).Asb * (fy - 0.85 * fc)) * d_x
    '        M_Y += (Lista_Refuerzo(i).Asb * (fy - 0.85 * fc)) * d_y
    '    Next
    '    Dim C_X As Single = M_X / (Fuerza_Concreto + Fuerza_Refuerzo)
    '    Dim C_Y As Single = M_Y / (Fuerza_Concreto + Fuerza_Refuerzo)

    '    Dim Pmax As Single = Fuerza_Concreto + Fuerza_Refuerzo
    '    Dim Pmin As Single = -Fuerza_Refuerzo

    '    Dim Lista_Pn As New List(Of Single) : Lista_Pn.Add(Pmax)
    '    Dim Lista_Phi_Pn As New List(Of Single) : Lista_Phi_Pn.Add(Pmax * 0.65 * 0.8)
    '    Dim Lista_Mn_X As New List(Of Single) : Lista_Mn_X.Add(0)
    '    Dim Lista_Phi_Mn_X As New List(Of Single) : Lista_Phi_Mn_X.Add(0)
    '    Dim Lista_Mn_Y As New List(Of Single) : Lista_Mn_Y.Add(0)
    '    Dim Lista_Phi_Mn_Y As New List(Of Single) : Lista_Phi_Mn_Y.Add(0)

    '    Dim Elemento As New SRectangular.DI
    '    Elemento.Pn = Pmax
    '    Elemento.Mn_X = 0
    '    Elemento.Mn_Y = 0
    '    Elemento.Phi_Pn = Pmax * 0.65 * 0.8
    '    Elemento.Phi_Mn_X = 0
    '    Elemento.Phi_Mn_Y = 0
    '    SRectangular.Lista_Elementos.Add(Elemento)

    '    d = Y_max + Math.Abs(d)
    '    For C = (Y_max - Y_min) To 0.04 Step -(Math.Abs(Y_min) + Y_max - 0.04) / 10
    '        Dim Area_C = Area_Comprimida(Lista_Vertices_Rotados, C)
    '        Dim b1 As Single = 0.85 - (0.05 * (fc - 28) / 7)
    '        If b1 < 0.65 Then
    '            b1 = 0.65
    '        ElseIf b1 > 0.85 Then
    '            b1 = 0.85
    '        End If
    '        Dim F_Concreto As Single = b1 * fc * Area_C(0) * 1000
    '        Dim Mx_C As Single = F_Concreto * ((Area_C(2) / Area_C(0)) - C_X)
    '        Dim My_C As Single = F_Concreto * ((Area_C(1) / Area_C(0)) - C_Y)

    '        Dim Fst As Single = 0
    '        Dim Mst_X As Single = 0
    '        Dim Mst_Y As Single = 0
    '        For i = 0 To Lista_Refuerzo_Rotados.Count - 1
    '            Dim di As Single = (Y_max - Lista_Refuerzo_Rotados(i).Y)
    '            Dim esi As Single = (C - di) * 0.003 / C
    '            Dim fsi As Single = Es * esi
    '            If fsi > fy Then
    '                fsi = fy
    '            ElseIf fsi < -fy Then
    '                fsi = -fy
    '            End If
    '            Dim Fs As Single = fsi * Lista_Refuerzo(i).Asb / 1000
    '            If C >= di Then
    '                Fs = (fsi - 0.85 * fc) * Lista_Refuerzo(i).Asb / 1000
    '            End If
    '            Fst += Fs
    '            Mst_X += Fs * (Lista_Refuerzo_Rotados(i).X - C_X)
    '            Mst_Y += Fs * (Lista_Refuerzo_Rotados(i).Y - C_Y)
    '        Next
    '        Dim es1 As Single = (d - C) * 0.003 / C
    '        Dim Phi As Single
    '        If Math.Abs(es1) <= (fy / Es) Then
    '            Phi = 0.65
    '        ElseIf Math.Abs(es1) > (fy / Es) And Math.Abs(es1) <= (2.5 * (fy / Es)) Then
    '            Phi = 0.65 + (Math.Abs(es1) - 0.002) * (250 / 3)
    '        Else
    '            Phi = 0.9
    '        End If

    '        Dim Pn As Single = Fst + F_Concreto
    '        Dim Mn_X As Single = Mx_C + Mst_X
    '        Dim Mn_Y As Single = My_C + Mst_Y
    '        Dim Phi_Pn As Single = Pn * Phi
    '        If Pn * Phi > Pmax * 0.65 * 0.8 Then
    '            Phi_Pn = Pmax * 0.65 * 0.8
    '        End If
    '        Dim Phi_Mn_X As Single = Mn_X * Phi
    '        Dim Phi_Mn_Y As Single = Mn_Y * Phi

    '        Lista_Pn.Add(Pn)
    '        Lista_Mn_X.Add(Mn_X)
    '        Lista_Mn_Y.Add(Mn_Y)

    '        Lista_Phi_Pn.Add(Phi_Pn)
    '        Lista_Phi_Mn_X.Add(Phi_Mn_X)
    '        Lista_Phi_Mn_Y.Add(Phi_Mn_Y)


    '        Dim Elemento_ As New SRectangular.DI
    '        Elemento_.Pn = Pn
    '        Elemento_.Mn_X = Mn_X
    '        Elemento_.Mn_Y = Mn_Y
    '        Elemento_.Phi_Pn = Phi_Pn
    '        Elemento_.Phi_Mn_X = Phi_Mn_X
    '        Elemento_.Phi_Mn_Y = Phi_Mn_Y
    '        SRectangular.Lista_Elementos.Add(Elemento_)

    '    Next
    '    Lista_Pn.Add(Pmin)
    '    Lista_Mn_X.Add(0)
    '    Lista_Mn_Y.Add(0)

    '    Lista_Phi_Pn.Add(0.9 * Pmin)
    '    Lista_Phi_Mn_X.Add(0)
    '    Lista_Phi_Mn_Y.Add(0)

    '    Dim Elementos As New SRectangular.DI
    '    Elementos.Pn = Pmin
    '    Elementos.Mn_X = 0
    '    Elementos.Mn_Y = 0
    '    Elementos.Phi_Pn = 0.9 * Pmin
    '    Elementos.Phi_Mn_X = 0
    '    Elementos.Phi_Mn_Y = 0
    '    SRectangular.Lista_Elementos.Add(Elementos)

    'End Sub

    Public Function Area_Coordenadas(ByVal Lista_Coordenadas As List(Of PointF))
        Lista_Coordenadas.Add(Lista_Coordenadas(0))

        Dim Suma As Single
        Dim Mx As Single
        Dim My As Single
        For i = 0 To Lista_Coordenadas.Count - 2
            Suma += (Lista_Coordenadas(i + 1).X + Lista_Coordenadas(i).X) * (Lista_Coordenadas(i).Y - Lista_Coordenadas(i + 1).Y)
            Mx += (Lista_Coordenadas(i + 1).X - Lista_Coordenadas(i).X) * (Lista_Coordenadas(i + 1).Y ^ 2 + Lista_Coordenadas(i).Y ^ 2 + Lista_Coordenadas(i).Y * Lista_Coordenadas(i + 1).Y) / 6
            My += (Lista_Coordenadas(i + 1).Y - Lista_Coordenadas(i).Y) * (Lista_Coordenadas(i + 1).X ^ 2 + Lista_Coordenadas(i).X ^ 2 + Lista_Coordenadas(i).X * Lista_Coordenadas(i + 1).X) / 6
        Next
        Dim Resultados(2) : Resultados(0) = 0.5 * Suma : Resultados(1) = Mx : Resultados(2) = My

        Area_Coordenadas = Resultados
    End Function

    Public Function Rotacion_Coordenadas(ByVal Coordenada_X As Single, ByVal Coordenada_Y As Single, ByVal Angulo As Single)
        Dim Coordenadas(2)

        Coordenadas(0) = Coordenada_X * Math.Cos(Angulo) - Coordenada_Y * Math.Sin(Angulo)
        Coordenadas(1) = Coordenada_X * Math.Sin(Angulo) + Coordenada_Y * Math.Cos(Angulo)

        Rotacion_Coordenadas = Coordenadas

    End Function

    Public Function Area_Comprimida(ByVal Lista_Puntos As List(Of PointF), ByVal Eje_Neutro As Single)

        Dim Lista_P As New List(Of PointF)
        Lista_P.Clear()
        For i = 0 To Lista_Puntos.Count - 1
            Lista_P.Add(Lista_Puntos(i))
        Next

        Dim Lista As New List(Of PointF)
        Dim Y_max As Single = 0
        Dim Puntos_En_Compresion As Integer

        For i = 0 To Lista_P.Count - 1
            If Lista_P(i).Y > Y_max Then
                Y_max = Lista_P(i).Y
            End If
        Next
        For i = 0 To Lista_P.Count() - 2
            If Lista_P(i).Y > (Y_max - Eje_Neutro) Then
                Puntos_En_Compresion += 1
            End If
        Next

        For i = 0 To Lista_P.Count - 2
            Dim m As Single = (Lista_P(i).Y - Lista_P(i + 1).Y) / (Lista_P(i).X - Lista_P(i + 1).X)
            If m <> 0 Then
                If Lista_P(i).X + (Y_max - Eje_Neutro - Lista_P(i).Y) / m >= Math.Min(Lista_P(i).X, Lista_P(i + 1).X) And Lista_P(i).X + (Y_max - Eje_Neutro - Lista_P(i).Y) / m <= Math.Max(Lista_P(i).X, Lista_P(i + 1).X) Then
                    Dim Punto As New PointF
                    Punto.X = Lista_P(i).X + (Y_max - Eje_Neutro - Lista_P(i).Y) / m
                    Punto.Y = Y_max - Eje_Neutro
                    Lista.Add(Punto)
                    Lista_P.Add(Punto)
                End If
            End If
        Next

        Dim Lista_Puntos_A_Compresion As List(Of PointF) = Lista_P.FindAll(Function(P) P.Y >= Y_max - Eje_Neutro)
        Dim Quitar As List(Of PointF) = Quitar_Duplicados(Lista_Puntos_A_Compresion)
        Quitar.Add(Quitar(0))

        Dim Suma_Area As Single
        Dim Mx As Single
        Dim My As Single
        For i = 0 To Quitar.Count - 2
            Suma_Area += (Quitar(i).X + Quitar(i + 1).X) * (Quitar(i).Y - Quitar(i + 1).Y)
            Mx += (Quitar(i + 1).X - Quitar(i).X) * (Quitar(i + 1).Y ^ 2 + Quitar(i).Y ^ 2 + Quitar(i).Y * Quitar(i + 1).Y) / 6
            My += (Quitar(i + 1).Y - Quitar(i).Y) * (Quitar(i + 1).X ^ 2 + Quitar(i).X ^ 2 + Quitar(i).X * Quitar(i + 1).X) / 6
        Next
        Dim Resultados(2) : Resultados(0) = 0.5 * Suma_Area : Resultados(1) = Mx : Resultados(2) = My

        Area_Comprimida = Resultados

    End Function

    Public Function Quitar_Duplicados(ByVal Lista As List(Of PointF))
        Dim Lista_Pro As List(Of PointF) = Lista
        For j = 0 To Lista_Pro.Count - 1
            If j < Lista_Pro.Count Then
                Dim s = 0
                For i = 0 To Lista.Count - 1
                    If i < Lista.Count Then

                        If Lista_Pro(j).X = Lista(i).X And Lista_Pro(j).Y = Lista(i).Y Then
                            s += 1
                            If s > 1 Then
                                Lista.RemoveAt(i)
                            End If
                        End If
                    End If
                Next
            End If
        Next
        Quitar_Duplicados = Lista

    End Function


    ' Diagrama de interacción P-M para sección rectangular según NSR-10 / ACI 318.
    ' Usa el bloque rectangular de Whitney directamente sobre la sección rectangular
    ' sin depender de Area_Comprimida (que tiene limitaciones para polígonos).
    ' Retorna: (φMn, φPn, Mn, Pn) — mismo orden que el resto del código.
    ''' <summary>
    ''' φ de flexo-compresión (NSR-10 C.9.3.2.2, C.10.3.3 y C.10.3.4),
    ''' ÚNICA definición del programa (motor rectangular, módulo 10 rotado y
    ''' circular, pilas, columnas circulares).
    '''   εt ≤ εy (incluye compresión, εt &lt; 0) → φc = 0.65 estribos / 0.75 espiral
    '''   εt ≥ 0.005                          → 0.90
    '''   entre ambos                         → φc + (0.90 − φc)·(εt − εy)/(0.005 − εy)
    ''' εt = deformación de la barra más traccionada, CON SIGNO (+ tracción).
    ''' Hasta 2026-11-27 cada motor tenía la suya: con Math.Abs(εt) una barra
    ''' comprimida subía φ, y el motor rectangular cerraba la transición en
    ''' 2.5·εy = 0.00525 en vez de 0.005, con lo que φ llegaba a 0.92.
    ''' </summary>
    Public Function PhiFlexoCompresion(es_t As Double, ey As Double,
                                       Optional espiral As Boolean = False) As Single
        Const ET_TRACCION As Double = 0.005
        Dim phiC As Double = If(espiral, 0.75, 0.65)
        If es_t <= ey Then Return CSng(phiC)
        If es_t >= ET_TRACCION OrElse ey >= ET_TRACCION Then Return 0.9F
        Return CSng(phiC + (0.9 - phiC) * (es_t - ey) / (ET_TRACCION - ey))
    End Function

    Public Function Funcion_Diagrama_Interaccion(ByVal B As Single, ByVal H As Single,
                                                 ByVal Lista_Refuerzo As List(Of RefuerzoSimple),
                                                 ByVal fc As Single, ByVal fy As Single,
                                                 ByVal Es As Single, ByVal Angulo As Single) _
        As (List(Of Single), List(Of Single), List(Of Single), List(Of Single))

        If Lista_Refuerzo Is Nothing OrElse Lista_Refuerzo.Count = 0 Then
            Return (New List(Of Single), New List(Of Single), New List(Of Single), New List(Of Single))
        End If

        ' ── β₁ (NSR-10 C.10.2.7.3) ────────────────────────────────────────
        Dim beta1 As Single = CSng(Math.Max(0.65, Math.Min(0.85, 0.85 - 0.05 * (fc - 28) / 7)))

        ' ── Rotar barras (para Angulo ≠ 0) ───────────────────────────────
        Dim angRad As Double = Angulo * Math.PI / 180.0
        Dim cosA As Single = CSng(Math.Cos(angRad))
        Dim sinA As Single = CSng(Math.Sin(angRad))

        ' Cada barra con su fy (RefuerzoSimple.Fy; 0 = el fy general). La malla
        ' electrosoldada de muros entra con 490 MPa y las barras con 420.
        Dim barras As New List(Of (Yr As Single, Asb As Single, Fy As Single))
        Dim Y_barra_min As Single = Single.MaxValue
        Dim fy_extrema As Single = fy

        For Each ref As RefuerzoSimple In Lista_Refuerzo
            Dim yr As Single = CSng(ref.Coordenada_X * sinA + ref.Coordenada_Y * cosA)
            barras.Add((yr, ref.Asb, ref.FyEfectivo(fy)))
            If yr < Y_barra_min Then Y_barra_min = yr : fy_extrema = ref.FyEfectivo(fy)
        Next

        ' ── Geometría (fibra comprimida = Y_top = H/2 para Angulo=0) ─────
        Dim Y_top As Single = H / 2.0F
        Dim d_util As Single = Y_top - Y_barra_min   ' profundidad total (fibra → barra más traccionada)

        ' ── Pmax: compresión pura NSR-10 C.10.3.5 ────────────────────────
        '    P₀ = 0.85·f'c·(Ag - ΣAsb) + fy·ΣAsb    [kN]
        '    Pn_max = 0.80·P₀ (C.10.3.5.1 — elementos con estribos, tope de
        '    la meseta en el diagrama nominal). El diagrama φ queda limitado
        '    a 0.65·0.80·P₀ por el producto de φ y Pn_max.
        Dim Ag As Single = B * H
        Dim Ast_m2 As Single = Lista_Refuerzo.Sum(Function(r) r.Asb) / 1_000_000
        ' Σ fy_i·As_i [kN] (cada barra con su fy)
        Dim FyAs_kN As Single = barras.Sum(Function(bb) bb.Fy * bb.Asb) / 1000.0F
        Dim P0 As Single = 0.85F * fc * (Ag - Ast_m2) * 1000 + FyAs_kN
        Dim Pn_max As Single = 0.8F * P0
        Dim Pmax_phi As Single = 0.65F * Pn_max   ' = 0.65·0.8·P₀

        ' ── Pmin: tracción pura ───────────────────────────────────────────
        Dim Pmin As Single = -FyAs_kN
        Dim Pmin_phi As Single = 0.9 * Pmin

        ' ── Listas de salida ─────────────────────────────────────────────
        Dim Lista_Pn As New List(Of Single)
        Dim Lista_Phi_Pn As New List(Of Single)
        Dim Lista_Mn As New List(Of Single)
        Dim Lista_Phi_Mn As New List(Of Single)

        ' ── Evaluación de un eje neutro c (válido también para c > H) ─────
        '    Devuelve Pn SIN recortar, Mn y φ. Con c > H el bloque de Whitney
        '    queda en a = H y todas las barras se comprimen: Pn → P₀, Mn → 0.
        Dim Evaluar = Function(c As Single) As (Pn As Single, Mn As Single, Phi As Single)
                          Dim a As Single = Math.Min(beta1 * c, H)
                          Dim Cc As Single = 0.85F * fc * B * a * 1000
                          Dim Yc As Single = Y_top - a / 2.0F
                          Dim Fst As Single = 0.0F
                          Dim Mst As Single = 0.0F
                          For Each bar In barras
                              Dim di As Single = Y_top - bar.Yr
                              Dim esi As Single = (c - di) * 0.003F / c
                              Dim fsi As Single = Math.Max(-bar.Fy, Math.Min(bar.Fy, Es * esi))
                              ' Se descuenta 0.85·fc al acero dentro del bloque comprimido
                              ' (igual que AnalisisSeccionV2Service): ese concreto ya se
                              ' contó en el bloque de Whitney.
                              Dim Fs_bar As Single = If(di < c,
                                                       (fsi - 0.85F * fc) * bar.Asb / 1000,
                                                       fsi * bar.Asb / 1000)
                              Fst += Fs_bar
                              Mst += Fs_bar * bar.Yr
                          Next
                          ' φ (NSR-10 C.9.3.2.2) por la deformación de la barra más traccionada
                          Dim es_t As Single = (d_util - c) * 0.003F / c
                          Return (Cc + Fst, Math.Abs(Cc * Yc + Mst), PhiFlexoCompresion(es_t, fy_extrema / Es))
                      End Function

        Dim Agregar = Sub(Pn As Single, Mn As Single, phi As Single)
                          Dim PnC As Single = Math.Min(Pn, Pn_max)
                          Lista_Pn.Add(PnC)
                          Lista_Mn.Add(Mn)
                          Lista_Phi_Pn.Add(Math.Min(phi * PnC, Pmax_phi))
                          Lista_Phi_Mn.Add(phi * Mn)
                      End Sub

        ' ── Meseta de compresión (NSR-10 C.10.3.6: Pn ≤ 0.80·P₀) ──────────
        '    Es HORIZONTAL: va de (M=0, 0.8·P₀) hasta donde la curva real corta
        '    0.8·P₀, en un c* que suele ser MAYOR que H. Hasta 2026-11-27 el
        '    barrido empezaba en c = H, donde a = β₁·H < H y en un muro
        '    Pn(H) ≈ 0.72·P₀ < 0.8·P₀: el recorte no actuaba y el punto (0, 0.8·P₀)
        '    se unía con (M(H), Pn(H)) formando una DIAGONAL (pico). Era del lado
        '    conservador: quitaba capacidad en compresión alta.
        Lista_Pn.Add(Pn_max) : Lista_Phi_Pn.Add(Pmax_phi)
        Lista_Mn.Add(0) : Lista_Phi_Mn.Add(0)

        Dim c_ini As Single = H
        Dim enH = Evaluar(H)
        If enH.Pn < Pn_max Then
            ' Bisección de c* en [H, 50·H]: Pn(c) crece con c y tiende a P₀ > 0.8·P₀.
            Dim lo As Single = H, hi As Single = 50.0F * H
            For it = 0 To 60
                Dim mid = (lo + hi) / 2.0F
                If Evaluar(mid).Pn >= Pn_max Then hi = mid Else lo = mid
                If hi - lo < 0.00001F * H Then Exit For
            Next
            Dim cStar As Single = hi
            Dim enCStar = Evaluar(cStar)
            Agregar(Pn_max, enCStar.Mn, enCStar.Phi)          ' extremo derecho de la meseta
            ' Tramo c* → H (por encima de H): la curva baja desde la meseta.
            Dim nTramo As Integer = 10
            For k As Integer = 1 To nTramo - 1
                Dim c As Single = cStar - k * (cStar - H) / nTramo
                Dim e = Evaluar(c)
                Agregar(e.Pn, e.Mn, e.Phi)
            Next
        End If

        ' ── Barrido de eje neutro: c de H hasta 0.04 m (50 pasos) ─────────
        Dim n_pasos As Integer = 50
        Dim c_fin As Single = 0.04
        Dim paso As Single = (c_ini - c_fin) / n_pasos

        For k As Integer = 0 To n_pasos
            Dim c As Single = c_ini - k * paso
            Dim e = Evaluar(c)
            ' Si Pn(c) > 0.8·P₀ (c < c* dentro de H) se recorta: sigue la meseta.
            Agregar(e.Pn, e.Mn, e.Phi)
        Next

        ' Punto final: tracción pura (M=0, P=Pmin)
        Lista_Pn.Add(Pmin) : Lista_Phi_Pn.Add(Pmin_phi)
        Lista_Mn.Add(0) : Lista_Phi_Mn.Add(0)

        ' Retorno: (φMn, φPn, Mn, Pn)
        Return (Lista_Phi_Mn, Lista_Phi_Pn, Lista_Mn, Lista_Pn)

    End Function



End Module
