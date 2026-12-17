''' <summary>
''' Chequeos adicionales del dado que destraba tener refuerzo completo:
'''
''' 1. Rigidez y clasificación (criterio λ = h_dado / L_claro_max).
''' 2. Momento residual al pilote cuando el dado es flexible.
''' 3. Punzonamiento por columna (NSR-10 C.11.11, adaptado al dado).
''' 4. Longitud de desarrollo del tensor en zona nodal (C.23.4.2).
''' 5. Cuantía mínima de retracción/temperatura (C.10.5.4), 0.0018·b·h por cara.
'''
''' Sin dependencias de UI, testeable desde ARCO.Tests.
''' Convención C/D habitual: 0 = sentinela "no aplica".
''' </summary>
Public Module DadoChequeosService

    Public Const UMBRAL_LAMBDA As Double = 0.5
    Public Const CUANTIA_MIN_FLEXION As Double = 0.0018  ' NSR-10 C.10.5.4 (retracción/temperatura en losas)

    ' ─── 1) Rigidez del dado ───────────────────────────────────────

    ''' <summary>
    ''' λ = h_dado / L_claro_max entre pilotes. L_claro_max es la distancia
    ''' libre entre los dos pilotes más alejados en el grupo (no entre ejes,
    ''' sino cara a cara — con la salvedad de que en dados típicos el diámetro
    ''' del pilote es chico comparado con el claro, así que entre ejes es una
    ''' buena aproximación).
    '''
    ''' Si λ ≥ 0.5: dado rígido → cabezal se comporta como sólido rígido →
    ''' el momento del apoyo se convierte íntegramente en ΔP entre pilotes.
    ''' Si λ < 0.5: dado flexible → el dado se flexiona y parte del momento
    ''' llega como flexión al pilote.
    ''' </summary>
    Public Function CalcularLambdaRigidez(tipoDado As TipoDado) As Double
        If tipoDado Is Nothing OrElse tipoDado.Pilotes Is Nothing OrElse
           tipoDado.Pilotes.Count < 2 OrElse tipoDado.Espesor <= 0 Then
            Return Double.MaxValue  ' sin pilotes a comparar, trivialmente rígido
        End If
        Dim claroMax As Double = 0
        For i = 0 To tipoDado.Pilotes.Count - 1
            For j = i + 1 To tipoDado.Pilotes.Count - 1
                Dim dx = tipoDado.Pilotes(i).X_Local - tipoDado.Pilotes(j).X_Local
                Dim dy = tipoDado.Pilotes(i).Y_Local - tipoDado.Pilotes(j).Y_Local
                Dim d = Math.Sqrt(dx * dx + dy * dy)
                If d > claroMax Then claroMax = d
            Next
        Next
        If claroMax <= 0 Then Return Double.MaxValue
        Return tipoDado.Espesor / claroMax
    End Function

    ''' <summary>
    ''' Factor de participación β_M del momento residual al pilote.
    ''' Interpolación lineal: rígido (λ=0.5) → 0; dado inexistente (λ=0) → 1.
    ''' </summary>
    Public Function CalcularBetaM(lambda As Double) As Double
        If lambda >= UMBRAL_LAMBDA Then Return 0.0
        If lambda <= 0 Then Return 1.0
        Return (UMBRAL_LAMBDA - lambda) / UMBRAL_LAMBDA
    End Function

    ''' <summary>
    ''' Distribuye el momento residual del apoyo entre los pilotes del grupo.
    ''' Reparto uniforme (conservador — en realidad los pilotes alejados del
    ''' centroide toman más, pero sin FEM del dado es la aproximación limpia).
    ''' Los momentos de entrada son los MX, MY del apoyo gobernante (local,
    ''' ya rotados si el dado tiene AnguloPlanta ≠ 0).
    ''' </summary>
    ''' <summary>Flexo-compresión de los pilotes de un dado (sin estado compartido).</summary>
    Public Class ResultadoFlexoDado
        ''' <summary>Momento residual en cada pilote [kN·m] (reparto uniforme).</summary>
        Public Property M_X_Pilote As Double
        Public Property M_Y_Pilote As Double
        ''' <summary>C/D de cada pilote (mismo orden que TipoDado.Pilotes; 0 = no aplica).</summary>
        Public Property CD_Pilote As Double() = New Double() {}
        Public Property CD_Minimo As Double
        Public Property Combo As String = ""
    End Class

    ''' <summary>
    ''' Flexo-compresión biaxial de cada pilote si el dado es flexible (β_M > 0) o
    ''' tiene un solo pilote. Recorre todas las combinaciones de diseño, cada una
    ''' con su axial y su momento (PiloteService.MomentoPorPilote); Combo y M son
    ''' los de la que gobierna. Micropilotes con momento: C/D = 0.01 (no se
    ''' diseñan a flexión) para que la UI lo marque.
    ''' Función pura: no escribe en el dado ni en el tipo (la usa también el detalle).
    ''' </summary>
    Public Function EvaluarFlexoPilotes(d As Dado, td As TipoDado,
                                        rGeot As PiloteService.ResultadoDado,
                                        contenedor As cPilotes) As ResultadoFlexoDado
        Dim res As New ResultadoFlexoDado()
        If d Is Nothing OrElse td Is Nothing OrElse td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Return res
        res.CD_Pilote = New Double(td.Pilotes.Count - 1) {}
        If rGeot Is Nothing OrElse (d.Beta_M <= 0 AndAlso td.Pilotes.Count > 1) Then Return res

        ' Todas las combinaciones de diseño, no solo la de mayor compresión: la que
        ' gobierna suele tener poca axial y mucho momento.
        Dim cdMin = Double.MaxValue, mMax = -1.0
        For i = 0 To td.Pilotes.Count - 1
            Dim demandas = PiloteService.DemandasPilote(d, td, rGeot, contenedor, i)
            For Each q In demandas
                If cdMin = Double.MaxValue AndAlso q.Mu_kNm > mMax + 0.000001 Then
                    mMax = q.Mu_kNm
                    res.M_X_Pilote = q.Mx_kNm : res.M_Y_Pilote = q.My_kNm : res.Combo = q.Combo
                End If
            Next
            Dim tpPil = contenedor?.BuscarTipoPilote(td.Pilotes(i).NombreTipoPilote)
            ' La pila se revisa con PilaService (PiloteService.EvaluarPilas).
            If tpPil Is Nothing OrElse tpPil.RefuerzoPorDefinir OrElse tpPil.EsPila() Then Continue For
            Dim di = If(tpPil.Tipo = eTipoPilote.Micropilote, Nothing, PiloteService.DiagramaInteraccionPilote(tpPil))
            For Each q In demandas
                If q.Mu_kNm <= 0.01 Then Continue For
                Dim cd = If(di Is Nothing, 0.01, PiloteService.FlexoConDiagrama(di, q.Pu_kN, q.Mx_kNm, q.My_kNm).CD)
                If res.CD_Pilote(i) = 0 OrElse cd < res.CD_Pilote(i) Then res.CD_Pilote(i) = cd
                If cd < cdMin Then
                    cdMin = cd
                    res.M_X_Pilote = q.Mx_kNm : res.M_Y_Pilote = q.My_kNm : res.Combo = q.Combo
                End If
            Next
        Next
        res.CD_Minimo = If(cdMin < Double.MaxValue, cdMin, 0)
        Return res
    End Function

    Public Sub DistribuirMomentoResidual(tipoDado As TipoDado,
                                         MX_apoyo_kNm As Double, MY_apoyo_kNm As Double,
                                         betaM As Double)
        If tipoDado Is Nothing OrElse tipoDado.Pilotes Is Nothing Then Return
        Dim n = tipoDado.Pilotes.Count
        If n = 0 Then Return
        Dim mxP = betaM * MX_apoyo_kNm / n
        Dim myP = betaM * MY_apoyo_kNm / n
        For Each p In tipoDado.Pilotes
            p.M_Residual_X = mxP
            p.M_Residual_Y = myP
        Next
    End Sub

    ' ─── 2) Punzonamiento por columna (NSR-10 C.11.11) ───────────────

    ''' <summary>
    ''' Perímetro crítico b0 alrededor de la columna, a d/2 de la cara.
    ''' Asume columna rectangular con lados LadoColumna_X, LadoColumna_Y, y
    ''' columna totalmente embebida (perímetro cerrado). La hipótesis es
    ''' razonable en dados típicos donde la columna está lejos del borde;
    ''' casos de columna en borde del dado no se cubren en v1.
    ''' </summary>
    Public Function PerimetroCriticoColumna(tipoDado As TipoDado, d As Double) As Double
        If tipoDado Is Nothing OrElse d <= 0 Then Return 0
        Return 2.0 * (tipoDado.LadoColumna_X + d) + 2.0 * (tipoDado.LadoColumna_Y + d)
    End Function

    ''' <summary>
    ''' Resultado del chequeo de punzonamiento por columna.
    ''' </summary>
    Public Class ResultadoPunzonamiento
        Public Property Vu_kN As Double
        Public Property Vc_kN As Double
        Public Property PhiVc_kN As Double
        Public Property b0_m As Double
        Public Property d_m As Double
        Public Property CD As Double     ' φVc / Vu
        Public Property Advertencia As String = ""
    End Class

    ''' <summary>
    ''' Vc por columna en dados, usando el mínimo de los tres límites de
    ''' NSR-10 C.11.11.2.1 (losa bidireccional), con φ=0.75 ya aplicado. Vu
    ''' se toma como la suma de Pu_max de los pilotes que caen FUERA del
    ''' perímetro crítico (contribuyen al esfuerzo que perfora el dado hacia
    ''' arriba). Pilotes dentro del perímetro crítico no contribuyen (su
    ''' reacción pasa directamente al nodo de la columna sin cruzar la
    ''' sección crítica).
    ''' </summary>
    Public Function EvaluarPunzonamientoColumna(tipoDado As TipoDado,
                                                resultado As PiloteService.ResultadoDado,
                                                Optional anguloColumnaRel As Double = 0) As ResultadoPunzonamiento
        If tipoDado Is Nothing Then Return New ResultadoPunzonamiento()
        Return EvaluarPunzonamientoEnPunto(tipoDado, resultado,
                                           tipoDado.ColumnaX, tipoDado.ColumnaY,
                                           tipoDado.LadoColumna_X, tipoDado.LadoColumna_Y,
                                           anguloColumnaRel)
    End Function

    ''' <summary>
    ''' Punzonamiento de UNA columna con centro (xc, yc) en ejes locales del
    ''' dado, lados ladoX × ladoY medidos en los ejes de la columna, y la
    ''' columna girada anguloRel grados respecto al dado. Cada pilote se pasa
    ''' a los ejes de la columna para decidir si cae fuera del perímetro
    ''' crítico. Lo usan el dado de un apoyo y cada columna del dado combinado.
    ''' Antes del 2026-12-14 el perímetro iba centrado en el origen y alineado
    ''' al dado, sin importar dónde ni cómo estuviera la columna.
    ''' </summary>
    Public Function EvaluarPunzonamientoEnPunto(tipoDado As TipoDado,
                                                resultado As PiloteService.ResultadoDado,
                                                xc As Double, yc As Double,
                                                ladoX As Double, ladoY As Double,
                                                Optional anguloRel As Double = 0) As ResultadoPunzonamiento
        Dim r As New ResultadoPunzonamiento()
        If tipoDado Is Nothing OrElse resultado Is Nothing Then Return r
        If tipoDado.Fc <= 0 Then
            r.Advertencia = "fc del dado inválido."
            Return r
        End If
        Dim d = Math.Max(0.01, tipoDado.Espesor - tipoDado.Recub_Inf)
        r.d_m = d
        If ladoX <= 0 OrElse ladoY <= 0 Then
            r.Advertencia = "Columna sin dimensiones (LadoColumna_X/Y)."
            Return r
        End If
        r.b0_m = 2.0 * (ladoX + d) + 2.0 * (ladoY + d)

        ' β = relación larga/corta del lado de columna
        Dim beta = Math.Max(ladoX, ladoY) / Math.Max(1.0E-6, Math.Min(ladoX, ladoY))
        Const alfaS As Double = 40.0  ' columna interior del dado
        Dim raizFc = Math.Sqrt(tipoDado.Fc)

        ' Vc en MN·mm en el sistema internacional de NSR-10, lo pasamos a kN.
        Dim vc1 = 0.17 * (1 + 2 / beta) * raizFc * r.b0_m * d * 1000.0
        Dim vc2 = 0.083 * (alfaS * d / r.b0_m + 2) * raizFc * r.b0_m * d * 1000.0
        Dim vc3 = 0.33 * raizFc * r.b0_m * d * 1000.0
        r.Vc_kN = {vc1, vc2, vc3}.Min()
        r.PhiVc_kN = 0.75 * r.Vc_kN

        ' Vu: pilotes fuera del perímetro crítico (rectángulo de lados
        ' ladoX + d, ladoY + d, en los ejes de la columna).
        Dim halfX = (ladoX + d) * 0.5
        Dim halfY = (ladoY + d) * 0.5
        Dim rad = anguloRel * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Dim vu As Double = 0
        For Each rp In resultado.PorPilote
            If rp.Pu_Max <= 0 Then Continue For
            Dim dx = rp.X_Local - xc, dy = rp.Y_Local - yc
            Dim u = dx * cs + dy * sn       ' ejes de la columna
            Dim v = -dx * sn + dy * cs
            Dim fuera = Math.Abs(u) > halfX OrElse Math.Abs(v) > halfY
            If fuera Then vu += rp.Pu_Max
        Next
        r.Vu_kN = vu
        If vu > 0 Then r.CD = Math.Round(r.PhiVc_kN / vu, 2)
        Return r
    End Function

    ' ─── 3) Longitud de desarrollo del tensor (NSR-10 C.23.4.2 / C.12.2) ───

    ''' <summary>
    ''' ld requerida de una barra en tracción, barras rectas sin ganchos ni
    ''' revestimiento epóxico, concreto normal. Simplificación de C.12.2.2:
    ''' ld = 0.055·fy·db/√fc   para db ≤ #6 (Ø ≤ 19 mm)
    ''' ld = 0.075·fy·db/√fc   para db ≥ #7 (Ø ≥ 22 mm)
    ''' Resultado en metros; fy y fc en MPa; db en mm.
    ''' </summary>
    Public Function LdRequerida(fy As Double, fc As Double, db_mm As Double) As Double
        If fy <= 0 OrElse fc <= 0 OrElse db_mm <= 0 Then Return 0
        Dim factor As Double = If(db_mm <= 19.1, 0.055, 0.075)  ' #6 = 19.05 mm
        ' ld [mm] = factor · fy · db / √fc
        Return factor * fy * db_mm / Math.Sqrt(fc) / 1000.0
    End Function

    Public Class ResultadoLD
        Public Property Ld_Req_m As Double
        Public Property Ld_Disp_m As Double
        Public Property CD As Double
    End Class

    ''' <summary>
    ''' Chequeo por dirección: ld_disponible en el dado = distancia desde el eje
    ''' del pilote más alejado del centro (en la dirección de la barra) hasta el
    ''' borde del dado en esa misma dirección, menos el recubrimiento lateral.
    ''' Es una cota inferior conservadora (no considera ganchos — si hay ganchos
    ''' estándar, el ingeniero multiplica por 0.7 a mano según C.12.5).
    '''
    ''' "direccion" = eje del TENSOR del STM. El tensor en X (fuerza paralela al
    ''' eje X) se resiste con barras paralelas al eje X. Con la convención ARCO
    ''' (2026-12-15), barras paralelas al eje X = "NumBarras_Inf_Y" (barras
    ''' repartidas a lo largo de Y). Por eso el acceso a los campos va cruzado.
    ''' </summary>
    Public Function EvaluarLongitudDesarrollo(tipoDado As TipoDado,
                                              direccion As String) As ResultadoLD
        Dim r As New ResultadoLD()
        If tipoDado Is Nothing OrElse tipoDado.Pilotes Is Nothing OrElse
           tipoDado.Pilotes.Count = 0 Then Return r

        Dim esX = (direccion = "X")
        ' Barras paralelas al eje del tensor (acero que lo resiste):
        Dim numBarras = If(esX, tipoDado.NumBarras_Inf_Y, tipoDado.NumBarras_Inf_X)
        If numBarras <= 0 Then Return r
        Dim diametro = If(esX, tipoDado.Diametro_Barras_Inf_Y, tipoDado.Diametro_Barras_Inf_X)
        Dim db_mm = DiametroBarraEnMm(diametro)

        r.Ld_Req_m = LdRequerida(tipoDado.Fy, tipoDado.Fc, db_mm)

        ' ld disponible: desde el eje del pilote más exterior en la dirección de la
        ' barra hasta el borde del polígono del dado en esa misma dirección.
        Dim xMax As Double = 0, yMax As Double = 0
        For Each v In tipoDado.Poligono
            If Math.Abs(v.X) > xMax Then xMax = Math.Abs(v.X)
            If Math.Abs(v.Y) > yMax Then yMax = Math.Abs(v.Y)
        Next
        Dim ejePiloteMax As Double = 0
        For Each p In tipoDado.Pilotes
            Dim coord = If(esX, Math.Abs(p.X_Local), Math.Abs(p.Y_Local))
            If coord > ejePiloteMax Then ejePiloteMax = coord
        Next
        Dim bordeDado = If(esX, xMax, yMax)
        r.Ld_Disp_m = Math.Max(0, bordeDado - ejePiloteMax - tipoDado.Recub_Lat)
        If r.Ld_Req_m > 0 Then r.CD = Math.Round(r.Ld_Disp_m / r.Ld_Req_m, 2)
        Return r
    End Function

    ''' <summary>Convierte el diámetro de nomenclatura ARCO a mm. #3=9.5, #4=12.7, …</summary>
    Public Function DiametroBarraEnMm(barra As String) As Double
        If String.IsNullOrEmpty(barra) Then Return 0
        Select Case barra.Trim().ToUpperInvariant()
            Case "#2" : Return 6.4
            Case "#3" : Return 9.5
            Case "#4" : Return 12.7
            Case "#5" : Return 15.9
            Case "#6" : Return 19.1
            Case "#7" : Return 22.2
            Case "#8" : Return 25.4
            Case "#10" : Return 32.3
            Case Else : Return 0
        End Select
    End Function

    ' ─── 4) Cuantía mínima (NSR-10 C.10.5.4 / C.7.12) ──────────────────────

    Public Class ResultadoCuantiaMin
        ''' <summary>As_min por dirección [cm²] = ρ·b·h (total entre ambas caras).</summary>
        Public Property AsMinX_cm2 As Double
        Public Property AsMinY_cm2 As Double
        ''' <summary>As provisto sumado inferior + superior en cada dirección [cm²].</summary>
        Public Property AsProvX_cm2 As Double
        Public Property AsProvY_cm2 As Double
        ''' <summary>C/D = As_prov_total / As_min por dirección. 0 = sin refuerzo en esa dirección.</summary>
        Public Property CD_X As Double
        Public Property CD_Y As Double
        ''' <summary>C/D de cada cara individual (informativo — ya no manda).</summary>
        Public Property CD_Inf_X As Double
        Public Property CD_Inf_Y As Double
        Public Property CD_Sup_X As Double
        Public Property CD_Sup_Y As Double
        Public Property CD_Minimo As Double
    End Class

    ''' <summary>
    ''' Cuantía mínima por retracción y temperatura, NSR-10 C.10.5.4 / C.7.12
    ''' (= ACI 318 24.4.3). Para elementos con h > 0.25 m el refuerzo total
    ''' 0.0018·b·h se distribuye entre las DOS caras (superior + inferior).
    ''' Por eso el chequeo compara As_prov_total_dir = As_inf_dir + As_sup_dir
    ''' contra 0.0018·b·h, por dirección. Antes del 2026-12-15 se exigía
    ''' 0.0018·b·h en cada cara individualmente, lo que era 2x más exigente
    ''' que la norma y hacía fallar dados masivos con refuerzo bien distribuido.
    '''
    ''' Convención de barras del TipoDado (desde 2026-12-15): "NumBarras_Inf_X"
    ''' = barras REPARTIDAS A LO LARGO del lado X (perpendiculares al eje X,
    ''' paralelas al eje Y). Antes de esa fecha se interpretaba al revés;
    ''' cuando apareció el apoyo T4 con dado 11.44×5.9 la cuantía "en X" salía
    ''' 2.57 contra 0.5 en Y, pero el ingeniero ingresa los números pensando
    ''' "77 barras a lo largo de los 11.44 m" — eso es "en X" en los planos.
    '''
    ''' Para dirección X (barras repartidas en X) → b = ancho en X (bX).
    ''' Para dirección Y → b = ancho en Y (bY). h = Espesor del dado.
    ''' </summary>
    Public Function EvaluarCuantiaMinima(tipoDado As TipoDado) As ResultadoCuantiaMin
        Dim r As New ResultadoCuantiaMin()
        If tipoDado Is Nothing OrElse tipoDado.Poligono Is Nothing Then Return r

        Dim bX As Double = 0, bY As Double = 0
        For Each v In tipoDado.Poligono
            If Math.Abs(v.X) * 2 > bX Then bX = Math.Abs(v.X) * 2
            If Math.Abs(v.Y) * 2 > bY Then bY = Math.Abs(v.Y) * 2
        Next
        Dim h = tipoDado.Espesor
        If bX <= 0 OrElse bY <= 0 OrElse h <= 0 Then Return r

        ' As_min por dirección [cm²]: ρ·b·h, b y h en m → ×10 000 a cm².
        r.AsMinX_cm2 = CUANTIA_MIN_FLEXION * bX * h * 10000.0  ' barras EN X → b = bX
        r.AsMinY_cm2 = CUANTIA_MIN_FLEXION * bY * h * 10000.0  ' barras EN Y → b = bY

        Dim AsInfX_cm2 = tipoDado.NumBarras_Inf_X *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Inf_X) / 100.0
        Dim AsInfY_cm2 = tipoDado.NumBarras_Inf_Y *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Inf_Y) / 100.0
        Dim AsSupX_cm2 = tipoDado.NumBarras_Sup_X *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Sup_X) / 100.0
        Dim AsSupY_cm2 = tipoDado.NumBarras_Sup_Y *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Sup_Y) / 100.0

        r.AsProvX_cm2 = AsInfX_cm2 + AsSupX_cm2
        r.AsProvY_cm2 = AsInfY_cm2 + AsSupY_cm2

        ' C/D por dirección: As TOTAL (ambas caras) / As_min.
        If r.AsProvX_cm2 > 0 Then r.CD_X = Math.Round(r.AsProvX_cm2 / r.AsMinX_cm2, 2)
        If r.AsProvY_cm2 > 0 Then r.CD_Y = Math.Round(r.AsProvY_cm2 / r.AsMinY_cm2, 2)

        ' Informativo: C/D por cara individual (ya no entra al mínimo).
        If AsInfX_cm2 > 0 Then r.CD_Inf_X = Math.Round(AsInfX_cm2 / r.AsMinX_cm2, 2)
        If AsInfY_cm2 > 0 Then r.CD_Inf_Y = Math.Round(AsInfY_cm2 / r.AsMinY_cm2, 2)
        If AsSupX_cm2 > 0 Then r.CD_Sup_X = Math.Round(AsSupX_cm2 / r.AsMinX_cm2, 2)
        If AsSupY_cm2 > 0 Then r.CD_Sup_Y = Math.Round(AsSupY_cm2 / r.AsMinY_cm2, 2)

        ' Mínimo entre las direcciones que aplican (sentinela 0 excluida).
        Dim ls = {r.CD_X, r.CD_Y}.Where(Function(v) v > 0).ToList()
        r.CD_Minimo = If(ls.Count > 0, ls.Min(), 0)
        Return r
    End Function

    ' ─── 5) Flexión y cortante del dado como viga (dado de un apoyo) ───
    '
    ' El dado combinado ya se chequea como viga entre columnas en
    ' DadoCombinadoService.EvaluarVigaCombinada. Faltaba el dual del dado de un
    ' solo apoyo: seccionar en X y en Y usando la columna como sección crítica
    ' de flexión (cara de la columna) y a d de la cara para cortante (NSR-10
    ' C.15.4 / C.15.5). Antes solo quedaba cubierto por STM.
    '
    ' Convenciones del eje:
    '   · direccion="X" ⇒ se secciona a lo largo de X (planos perpendiculares a X).
    '     La "viga" va en X; el ancho b es el extensión del dado en Y.
    '   · Reacción de pilote > 0 (compresión) tracciona el acero INFERIOR.
    '   · Con reacciones negativas (tracción en los pilotes exteriores) aparece
    '     Mu_neg (tracciona el acero superior).

    ''' <summary>Resultado por dirección (X o Y) de flexión + cortante por sección.</summary>
    Public Class ResultadoFlexionCortanteSeccion
        Public Property Direccion As String = ""   ' "X" o "Y"
        Public Property Ancho_b As Double          ' extensión del dado perpendicular [m]
        Public Property D_Efectivo As Double
        ''' <summary>Peor Mu positivo en la cara de la columna [kN·m] (tracción abajo).</summary>
        Public Property Mu_Pos As Double
        Public Property Combo_Mu_Pos As String = ""
        ''' <summary>Peor Mu negativo en la cara de la columna [kN·m] (tracción arriba).</summary>
        Public Property Mu_Neg As Double
        Public Property Combo_Mu_Neg As String = ""
        ''' <summary>Peor Vu a d de la cara de la columna [kN].</summary>
        Public Property Vu As Double
        Public Property Combo_Vu As String = ""
        Public Property PhiVc_kN As Double
        Public Property As_Req_Inf_cm2 As Double
        Public Property As_Prov_Inf_cm2 As Double
        Public Property As_Req_Sup_cm2 As Double
        Public Property As_Prov_Sup_cm2 As Double
        Public Property CD_Flexion As Double       ' mín. entre CDs de cara aplicable
        Public Property CD_Cortante As Double
    End Class

    Private Const PHI_FLEXION_DADO As Double = 0.9
    Private Const PHI_CORTANTE_DADO As Double = 0.75

    ''' <summary>
    ''' As requerido [cm²] por el método clásico As = Mu / (φ·fy·0.9d).
    ''' Mu en kN·m, fy en MPa, d en m. j = 0.9 es la aproximación de siempre.
    ''' </summary>
    Public Function AsRequeridaFlexion(mu_kNm As Double, fy_MPa As Double, d_m As Double) As Double
        If mu_kNm <= 0 OrElse fy_MPa <= 0 OrElse d_m <= 0 Then Return 0
        Return mu_kNm * 1000000.0 / (PHI_FLEXION_DADO * fy_MPa * 0.9 * d_m * 1000.0) / 100.0
    End Function

    ''' <summary>
    ''' Flexión y cortante del dado de un APOYO como viga en la dirección indicada
    ''' ("X" o "Y"). Sección crítica de flexión en la cara de la columna; cortante
    ''' a d de la cara. Se chequean las dos caras (±s) y se toma la peor.
    '''
    ''' Para el dado combinado hay una ruta específica (DadoCombinadoService
    ''' EvaluarVigaCombinada) que usa el eje entre columnas; aquí devolvemos
    ''' resultado vacío para que no se confundan.
    ''' </summary>
    Public Function EvaluarFlexionCortante(dado As Dado, td As TipoDado,
                                           r As PiloteService.ResultadoDado,
                                           contenedor As cPilotes,
                                           direccion As String) As ResultadoFlexionCortanteSeccion
        Dim res As New ResultadoFlexionCortanteSeccion With {.Direccion = direccion}
        If dado Is Nothing OrElse td Is Nothing OrElse r Is Nothing Then Return res
        If dado.EsCombinado() Then Return res
        If td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Return res
        If td.Poligono Is Nothing OrElse td.Poligono.Count < 3 Then Return res
        If r.PorCombinacion Is Nothing OrElse r.PorCombinacion.Count = 0 Then Return res

        Dim esX = (direccion = "X")
        Dim sPil = r.PorPilote.Select(Function(p) If(esX, p.X_Local, p.Y_Local)).ToArray()

        ' Columna (punto de inserción del apoyo, según modo del dado).
        Dim ins = DadoCombinadoService.PuntoInsercion(dado, td)
        Dim xc = If(esX, ins.X, ins.Y)
        Dim lado = If(esX, td.LadoColumna_X, td.LadoColumna_Y)
        Dim halfCol = 0.5 * lado
        Dim s_cara_pos = xc + halfCol
        Dim s_cara_neg = xc - halfCol

        ' Extensión del polígono en la dirección del eje (para el peso por m) y
        ' en la dirección perpendicular (ancho b).
        Dim s_min = td.Poligono.Min(Function(v) If(esX, v.X, v.Y))
        Dim s_max = td.Poligono.Max(Function(v) If(esX, v.X, v.Y))
        Dim t_min = td.Poligono.Min(Function(v) If(esX, v.Y, v.X))
        Dim t_max = td.Poligono.Max(Function(v) If(esX, v.Y, v.X))
        res.Ancho_b = Math.Max(0, t_max - t_min)
        Dim d = Math.Max(0.01, td.Espesor - td.Recub_Inf)
        res.D_Efectivo = d

        ' Peso estabilizante, repartido como carga uniforme sobre el largo del dado.
        Dim peso = PiloteService.PesoEstabilizante(td, contenedor)
        Dim w = If(s_max > s_min, peso / (s_max - s_min), 0.0)

        Dim s_cort_pos = s_cara_pos + d
        Dim s_cort_neg = s_cara_neg - d

        Dim mPosMax = 0.0, mNegMax = 0.0, vMax = 0.0
        For Each rc In r.PorCombinacion
            If rc.Fuerzas Is Nothing OrElse rc.Fuerzas.Length <> sPil.Length Then Continue For

            ' Cara +s: equilibrio del cuerpo libre al lado +s de la sección.
            Dim m_pos = 0.0
            For i = 0 To sPil.Length - 1
                If sPil(i) > s_cara_pos Then m_pos += rc.Fuerzas(i) * (sPil(i) - s_cara_pos)
            Next
            Dim ell_r = Math.Max(0, s_max - s_cara_pos)
            m_pos -= w * ell_r * (ell_r * 0.5)

            ' Cara -s: espejo.
            Dim m_neg = 0.0
            For i = 0 To sPil.Length - 1
                If sPil(i) < s_cara_neg Then m_neg += rc.Fuerzas(i) * (s_cara_neg - sPil(i))
            Next
            Dim ell_l = Math.Max(0, s_cara_neg - s_min)
            m_neg -= w * ell_l * (ell_l * 0.5)

            ' m_pos positivo ⇒ tracción abajo en la cara +s; negativo ⇒ tracción arriba.
            ' El peor Mu+ es el más positivo entre ambas caras; el peor Mu− el más negativo.
            Dim mMayor = Math.Max(m_pos, m_neg)
            Dim mMenor = Math.Min(m_pos, m_neg)
            If mMayor > mPosMax Then
                mPosMax = mMayor
                res.Combo_Mu_Pos = rc.LoadCase
            End If
            If -mMenor > mNegMax Then
                mNegMax = -mMenor
                res.Combo_Mu_Neg = rc.LoadCase
            End If

            ' Cortante a d de cada cara: solo pilotes con centro MÁS ALLÁ de la
            ' sección crítica contribuyen (convención simple, del lado seguro).
            Dim v_pos = 0.0
            For i = 0 To sPil.Length - 1
                If sPil(i) > s_cort_pos Then v_pos += rc.Fuerzas(i)
            Next
            v_pos -= w * Math.Max(0, s_max - s_cort_pos)
            Dim v_neg = 0.0
            For i = 0 To sPil.Length - 1
                If sPil(i) < s_cort_neg Then v_neg += rc.Fuerzas(i)
            Next
            v_neg -= w * Math.Max(0, s_cort_neg - s_min)

            Dim vComboMax = Math.Max(Math.Abs(v_pos), Math.Abs(v_neg))
            If vComboMax > vMax Then
                vMax = vComboMax
                res.Combo_Vu = rc.LoadCase
            End If
        Next

        res.Mu_Pos = mPosMax
        res.Mu_Neg = mNegMax
        res.Vu = vMax

        ' As provisto en la dirección (barras paralelas al eje de la viga).
        ' Convención ARCO (2026-12-15): "NumBarras_Inf_X" = barras repartidas
        ' a lo largo del lado X → son perpendiculares al eje X → PARALELAS AL
        ' EJE Y. Por eso cuando la viga va en X (esX=True), su acero paralelo
        ' es "NumBarras_Inf_Y" (barras repartidas a lo largo de Y).
        Dim nInf = If(esX, td.NumBarras_Inf_Y, td.NumBarras_Inf_X)
        Dim dInf = If(esX, td.Diametro_Barras_Inf_Y, td.Diametro_Barras_Inf_X)
        Dim nSup = If(esX, td.NumBarras_Sup_Y, td.NumBarras_Sup_X)
        Dim dSup = If(esX, td.Diametro_Barras_Sup_Y, td.Diametro_Barras_Sup_X)
        res.As_Prov_Inf_cm2 = If(nInf > 0, nInf * Funciones_00_Varias.AreaRefuerzo(dInf) / 100.0, 0)
        res.As_Prov_Sup_cm2 = If(nSup > 0, nSup * Funciones_00_Varias.AreaRefuerzo(dSup) / 100.0, 0)
        res.As_Req_Inf_cm2 = AsRequeridaFlexion(res.Mu_Pos, td.Fy, d)
        res.As_Req_Sup_cm2 = AsRequeridaFlexion(res.Mu_Neg, td.Fy, d)

        Dim cds As New List(Of Double)
        If res.As_Req_Inf_cm2 > 0.01 Then
            cds.Add(If(res.As_Prov_Inf_cm2 > 0, Math.Round(res.As_Prov_Inf_cm2 / res.As_Req_Inf_cm2, 2), 0.01))
        End If
        If res.As_Req_Sup_cm2 > 0.01 Then
            cds.Add(If(res.As_Prov_Sup_cm2 > 0, Math.Round(res.As_Prov_Sup_cm2 / res.As_Req_Sup_cm2, 2), 0.01))
        End If
        res.CD_Flexion = If(cds.Count > 0, cds.Min(), 0)

        ' Cortante 1 dir, solo concreto: φVc = φ·0.17·√f'c·b·d [kN]
        If td.Fc > 0 AndAlso res.Ancho_b > 0 Then
            res.PhiVc_kN = PHI_CORTANTE_DADO * 0.17 * Math.Sqrt(td.Fc) * res.Ancho_b * d * 1000.0
        End If
        If res.Vu > 0.01 AndAlso res.PhiVc_kN > 0 Then
            res.CD_Cortante = Math.Round(res.PhiVc_kN / res.Vu, 2)
        End If
        Return res
    End Function

    ' ─── 6) Punzonamiento por pilote individual (NSR-10 C.15.5.4) ───
    '
    ' El perímetro crítico se idealiza como un cuadrado centrado en el pilote,
    ' a d/2 del borde del pilote: lado = D + d, b0 = 4(D + d). Para pilote
    ' circular con D ≪ lado del dado es prácticamente igual al perímetro
    ' circular 2π(D + d)/2 ≈ 3.14·(D + d) y el cuadrado 4·(D + d) queda del
    ' lado conservador.
    '
    ' Si el perímetro del pilote se solapa con la cara de la columna, la
    ' reacción se transmite al nodo sin atravesar la sección crítica (lo cubre
    ' el STM). En ese caso devolvemos CD = 0 (sentinela "no aplica") con una
    ' advertencia descriptiva.

    ''' <summary>Resultado de punzonamiento para un pilote individual.</summary>
    Public Class ResultadoPunzonamientoPilote
        Public Property Numero As Integer
        Public Property X_Local As Double
        Public Property Y_Local As Double
        Public Property Pu_Max_kN As Double
        Public Property Combo_Max As String = ""
        Public Property Diametro_m As Double
        Public Property b0_m As Double
        Public Property d_m As Double
        Public Property Vc_kN As Double
        Public Property PhiVc_kN As Double
        ''' <summary>φVc / Pu_max. 0 = no aplica (sin compresión o solape con columna).</summary>
        Public Property CD As Double
        Public Property Advertencia As String = ""
    End Class

    ''' <summary>Resultado agregado del punzonamiento por pilotes del dado.</summary>
    Public Class ResultadoPunzonamientoPilotes
        Public Property PorPilote As New List(Of ResultadoPunzonamientoPilote)
        Public Property CD_Minimo As Double
        ''' <summary>Número 1-based del pilote crítico; 0 si no aplica a ninguno.</summary>
        Public Property Pilote_Critico As Integer
        Public Property Advertencias As New List(Of String)
    End Class

    ''' <summary>
    ''' Punzonamiento por pilote: cada pilote con Pu_max > 0 puede perforar el
    ''' dado hacia arriba (dual al punzonamiento por columna hacia abajo).
    ''' Aplica a dados de un apoyo y a cada apoyo del combinado.
    ''' </summary>
    Public Function EvaluarPunzonamientoPorPilote(dado As Dado, td As TipoDado,
                                                  r As PiloteService.ResultadoDado,
                                                  contenedor As cPilotes) As ResultadoPunzonamientoPilotes
        Dim res As New ResultadoPunzonamientoPilotes()
        If dado Is Nothing OrElse td Is Nothing OrElse r Is Nothing Then Return res
        If td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Return res
        If td.Fc <= 0 Then
            res.Advertencias.Add("fc del dado inválido.")
            Return res
        End If

        Dim d = Math.Max(0.01, td.Espesor - td.Recub_Inf)
        Dim raizFc = Math.Sqrt(td.Fc)
        Dim puntos = DadoCombinadoService.PuntosDeCarga(dado, td)

        Dim cdMin = Double.MaxValue
        Dim critico As Integer = 0
        For i = 0 To r.PorPilote.Count - 1
            Dim rp = r.PorPilote(i)
            Dim tp = contenedor?.BuscarTipoPilote(rp.NombreTipoPilote)
            Dim D_m = If(tp IsNot Nothing AndAlso tp.Diametro > 0, tp.Diametro, 0.6)

            Dim rr As New ResultadoPunzonamientoPilote With {
                .Numero = rp.Numero,
                .X_Local = rp.X_Local, .Y_Local = rp.Y_Local,
                .Pu_Max_kN = rp.Pu_Max, .Combo_Max = rp.Combo_Max,
                .Diametro_m = D_m, .d_m = d}

            If rp.Pu_Max <= 0 Then
                rr.Advertencia = "Sin compresión en este pilote."
                res.PorPilote.Add(rr)
                Continue For
            End If

            ' Perímetro crítico cuadrado alrededor del pilote (lado = D + d).
            Dim lado = D_m + d
            rr.b0_m = 4.0 * lado

            ' Si el perímetro del pilote solapa con la cara de alguna columna
            ' que recibe, no aplica — lo cubre el STM / la conexión directa.
            Dim solape = False
            For Each pc In puntos
                Dim halfX = 0.5 * pc.LadoX + d * 0.5
                Dim halfY = 0.5 * pc.LadoY + d * 0.5
                ' Ejes de la columna.
                Dim rad = pc.AnguloRel * Math.PI / 180.0
                Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
                Dim dx = rp.X_Local - pc.X, dy = rp.Y_Local - pc.Y
                Dim u = dx * cs + dy * sn
                Dim v = -dx * sn + dy * cs
                ' Distancias del centro del pilote al "muro" del perímetro crítico
                ' de la columna (expandido en d/2). El perímetro cuadrado del
                ' pilote solapa si el centro del pilote está a menos de lado/2
                ' del borde del perímetro crítico de la columna.
                If Math.Abs(u) < halfX + lado * 0.5 AndAlso
                   Math.Abs(v) < halfY + lado * 0.5 Then
                    solape = True
                    Exit For
                End If
            Next

            If solape Then
                rr.Advertencia = "El perímetro crítico del pilote solapa con la columna (cubierto por STM)."
                res.PorPilote.Add(rr)
                Continue For
            End If

            ' Vc (NSR-10 C.11.11.2), para β = 1 (pilote circular). αs = 40 (interior).
            Const alfaS As Double = 40.0
            Const beta As Double = 1.0
            Dim vc1 = 0.17 * (1 + 2 / beta) * raizFc * rr.b0_m * d * 1000.0
            Dim vc2 = 0.083 * (alfaS * d / rr.b0_m + 2) * raizFc * rr.b0_m * d * 1000.0
            Dim vc3 = 0.33 * raizFc * rr.b0_m * d * 1000.0
            rr.Vc_kN = {vc1, vc2, vc3}.Min()
            rr.PhiVc_kN = 0.75 * rr.Vc_kN
            rr.CD = Math.Round(rr.PhiVc_kN / rp.Pu_Max, 2)

            If rr.CD > 0 AndAlso rr.CD < cdMin Then
                cdMin = rr.CD
                critico = rp.Numero
            End If
            res.PorPilote.Add(rr)
        Next

        res.CD_Minimo = If(cdMin < Double.MaxValue, cdMin, 0)
        res.Pilote_Critico = critico
        Return res
    End Function

    ' ─── 7) Orquestación: evalúa todos los chequeos adicionales y persiste ───

    ''' <summary>
    ''' Corre los chequeos adicionales (rigidez, momento residual, punzonamiento,
    ''' desarrollo, cuantía) para cada dado del contenedor y escribe los
    ''' resultados agregados en Dado.* para que la UI los pueda bindear.
    ''' Diseñado para llamarse DESPUÉS de PiloteService.EvaluarTodos y
    ''' STMService.EvaluarTodos.
    ''' </summary>
    Public Sub EvaluarTodos(contenedor As cPilotes)
        If contenedor Is Nothing Then Return

        For Each d In contenedor.Dados
            d.CD_Punzonamiento = 0
            d.CD_LD_Tensor_X = 0
            d.CD_LD_Tensor_Y = 0
            d.CD_Cuantia_Minima = 0
            d.CD_Flexion_Combinado = 0
            d.CD_Cortante_Combinado = 0
            d.CD_Flexion_X = 0
            d.CD_Flexion_Y = 0
            d.CD_Cortante_X = 0
            d.CD_Cortante_Y = 0
            d.CD_Punz_Pilote = 0
            d.Pilote_Critico_Punz = 0
            d.Lambda_Rigidez = 0
            d.EsRigido = True
            d.Beta_M = 0
            d.CD_FlexoCompresion = 0
            d.M_Residual_X_Pilote = 0
            d.M_Residual_Y_Pilote = 0
            d.Combo_Gob_Flexo = ""
            PiloteService.AsignarPilas(d, New List(Of Elemento_Pila))

            Dim td = PiloteService.DadoDeCalculo(d, contenedor)
            If td Is Nothing OrElse td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Continue For

            ' Rigidez y momento residual.
            Dim lambda = CalcularLambdaRigidez(td)
            d.Lambda_Rigidez = If(lambda < Double.MaxValue, lambda, 0)
            d.EsRigido = (lambda >= UMBRAL_LAMBDA)
            ' Un solo pilote toma todo el momento: no hay otro con quien hacer par.
            d.Beta_M = If(td.Pilotes.Count = 1, 1.0, CalcularBetaM(lambda))

            ' Punzonamiento por columna.
            Dim nombreTp = td.Pilotes.First().NombreTipoPilote
            Dim tp = contenedor.BuscarTipoPilote(nombreTp)
            If tp Is Nothing Then Continue For
            Dim rGeot = PiloteService.EvaluarDado(d, td, tp, contenedor)

            ' Flexo-compresión: resultados de ESTE dado (no del tipo, que lo
            ' comparten varios dados).
            Dim rFlexo = EvaluarFlexoPilotes(d, td, rGeot, contenedor)
            d.M_Residual_X_Pilote = rFlexo.M_X_Pilote
            d.M_Residual_Y_Pilote = rFlexo.M_Y_Pilote
            d.CD_FlexoCompresion = rFlexo.CD_Minimo
            d.Combo_Gob_Flexo = rFlexo.Combo
            PiloteService.AsignarPilas(d, PiloteService.EvaluarPilas(d, td, contenedor))

            ' Apoyo directo sobre una pila: no hay dado que revisar.
            If d.EsApoyoDirecto() Then Continue For

            ' Punzonamiento: una columna, o cada columna del dado combinado con
            ' sus pilotes tributarios (peor C/D).
            d.CD_Punzonamiento = DadoCombinadoService.CDPunzonamiento(d, td, rGeot)

            ' Dado combinado: flexión y cortante como viga entre columnas.
            ' Dado de un apoyo: flexión y cortante por sección en X e Y.
            If d.EsCombinado() Then
                Dim rViga = DadoCombinadoService.EvaluarVigaCombinada(d, td, rGeot, contenedor)
                d.CD_Flexion_Combinado = rViga.CD_Flexion
                d.CD_Cortante_Combinado = rViga.CD_Cortante
            Else
                Dim rFcX = EvaluarFlexionCortante(d, td, rGeot, contenedor, "X")
                Dim rFcY = EvaluarFlexionCortante(d, td, rGeot, contenedor, "Y")
                d.CD_Flexion_X = rFcX.CD_Flexion
                d.CD_Flexion_Y = rFcY.CD_Flexion
                d.CD_Cortante_X = rFcX.CD_Cortante
                d.CD_Cortante_Y = rFcY.CD_Cortante
            End If

            ' Punzonamiento por pilote individual (aplica siempre si hay pilotes
            ' en compresión; en combinado se evalúa igual, cada pilote vs la
            ' columna que tenga más cerca).
            Dim rPp = EvaluarPunzonamientoPorPilote(d, td, rGeot, contenedor)
            d.CD_Punz_Pilote = rPp.CD_Minimo
            d.Pilote_Critico_Punz = rPp.Pilote_Critico

            ' Desarrollo tensor.
            Dim rLDX = EvaluarLongitudDesarrollo(td, "X")
            Dim rLDY = EvaluarLongitudDesarrollo(td, "Y")
            d.CD_LD_Tensor_X = rLDX.CD
            d.CD_LD_Tensor_Y = rLDY.CD

            ' Cuantía mínima.
            Dim rCM = EvaluarCuantiaMinima(td)
            d.CD_Cuantia_Minima = rCM.CD_Minimo
        Next
    End Sub

End Module
