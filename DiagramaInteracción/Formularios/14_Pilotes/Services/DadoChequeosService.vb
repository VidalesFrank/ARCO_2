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
    ''' Flexo-compresión biaxial de cada pilote si el dado es flexible (β_M > 0).
    ''' Momento del apoyo = el de la combinación que gobierna la compresión; en
    ''' el dado combinado, la suma de los momentos de TODAS sus columnas en esa
    ''' combinación (antes solo el apoyo principal). Se reparte uniforme:
    ''' M_pilote = β_M · M / n. Micropilotes: C/D = 0.01 (no se diseñan a
    ''' flexión) para que la UI lo marque.
    ''' Función pura: no escribe en el dado ni en el tipo (la usa también el detalle).
    ''' </summary>
    Public Function EvaluarFlexoPilotes(d As Dado, td As TipoDado,
                                        rGeot As PiloteService.ResultadoDado,
                                        contenedor As cPilotes) As ResultadoFlexoDado
        Dim res As New ResultadoFlexoDado()
        If d Is Nothing OrElse td Is Nothing OrElse td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Return res
        res.CD_Pilote = New Double(td.Pilotes.Count - 1) {}
        If d.Beta_M <= 0 OrElse rGeot Is Nothing Then Return res

        Dim combo = If(d.Combo_Gob_Compresion, "")
        res.Combo = combo
        Dim mxT = 0.0, myT = 0.0
        For Each pc In DadoCombinadoService.PuntosDeCarga(d, td)
            Dim cb = pc.BuscarCombinacion(combo)
            If cb Is Nothing Then Continue For
            Dim mL = PiloteService.RotarMomentoAGlobalALocal(cb.MX, cb.MY, d.AnguloPlanta)
            mxT += mL.Item1 : myT += mL.Item2
        Next
        Dim n = td.Pilotes.Count
        res.M_X_Pilote = d.Beta_M * mxT / n
        res.M_Y_Pilote = d.Beta_M * myT / n

        Dim cdMin = Double.MaxValue
        For i = 0 To n - 1
            Dim pp = td.Pilotes(i)
            Dim rp = If(i < rGeot.PorPilote.Count, rGeot.PorPilote(i), Nothing)
            If rp Is Nothing OrElse rp.Pu_Max <= 0 Then Continue For
            Dim tpPil = contenedor?.BuscarTipoPilote(pp.NombreTipoPilote)
            If tpPil Is Nothing Then Continue For
            If tpPil.Tipo = eTipoPilote.Micropilote Then
                res.CD_Pilote(i) = 0.01
            Else
                res.CD_Pilote(i) = PiloteService.EvaluarFlexoCompresionBiaxial(
                    tpPil, rp.Pu_Max, res.M_X_Pilote, res.M_Y_Pilote).CD
            End If
            If res.CD_Pilote(i) > 0 AndAlso res.CD_Pilote(i) < cdMin Then cdMin = res.CD_Pilote(i)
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
    ''' </summary>
    Public Function EvaluarLongitudDesarrollo(tipoDado As TipoDado,
                                              direccion As String) As ResultadoLD
        Dim r As New ResultadoLD()
        If tipoDado Is Nothing OrElse tipoDado.Pilotes Is Nothing OrElse
           tipoDado.Pilotes.Count = 0 Then Return r

        Dim esX = (direccion = "X")
        Dim numBarras = If(esX, tipoDado.NumBarras_Inf_X, tipoDado.NumBarras_Inf_Y)
        If numBarras <= 0 Then Return r
        Dim diametro = If(esX, tipoDado.Diametro_Barras_Inf_X, tipoDado.Diametro_Barras_Inf_Y)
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
        ''' <summary>C/D = As_provisto / As_min por cara. 0 = no aplica (sin refuerzo en esa cara).</summary>
        Public Property CD_Inf_X As Double
        Public Property CD_Inf_Y As Double
        Public Property CD_Sup_X As Double
        Public Property CD_Sup_Y As Double
        Public Property CD_Minimo As Double
    End Class

    ''' <summary>
    ''' As_min [cm²] = ρ·b·h, donde b y h están en metros. Convierte a cm².
    ''' Para dirección X (barras paralelas a X) → b = ancho del dado en Y.
    ''' Para dirección Y (barras paralelas a Y) → b = ancho del dado en X.
    ''' h = Espesor del dado.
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

        ' As_min por dirección en cm². bX, bY en m, h en m. Pasar a cm² × 10000.
        Dim AsMinX_cm2 = CUANTIA_MIN_FLEXION * bY * h * 10000.0  ' barras en X → ancho perp. = bY
        Dim AsMinY_cm2 = CUANTIA_MIN_FLEXION * bX * h * 10000.0  ' barras en Y → ancho perp. = bX

        Dim AsInfX_cm2 = tipoDado.NumBarras_Inf_X *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Inf_X) / 100.0
        Dim AsInfY_cm2 = tipoDado.NumBarras_Inf_Y *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Inf_Y) / 100.0
        Dim AsSupX_cm2 = tipoDado.NumBarras_Sup_X *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Sup_X) / 100.0
        Dim AsSupY_cm2 = tipoDado.NumBarras_Sup_Y *
                        Funciones_00_Varias.AreaRefuerzo(tipoDado.Diametro_Barras_Sup_Y) / 100.0

        If AsInfX_cm2 > 0 Then r.CD_Inf_X = Math.Round(AsInfX_cm2 / AsMinX_cm2, 2)
        If AsInfY_cm2 > 0 Then r.CD_Inf_Y = Math.Round(AsInfY_cm2 / AsMinY_cm2, 2)
        If AsSupX_cm2 > 0 Then r.CD_Sup_X = Math.Round(AsSupX_cm2 / AsMinX_cm2, 2)
        If AsSupY_cm2 > 0 Then r.CD_Sup_Y = Math.Round(AsSupY_cm2 / AsMinY_cm2, 2)

        ' Mínimo entre las caras que aplican (sentinela 0 excluida).
        Dim ls = {r.CD_Inf_X, r.CD_Inf_Y, r.CD_Sup_X, r.CD_Sup_Y}.Where(Function(v) v > 0).ToList()
        r.CD_Minimo = If(ls.Count > 0, ls.Min(), 0)
        Return r
    End Function

    ' ─── 5) Orquestación: evalúa todos los chequeos adicionales y persiste ───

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
            d.Lambda_Rigidez = 0
            d.EsRigido = True
            d.Beta_M = 0

            Dim td = contenedor.BuscarTipoDado(d.NombreTipoDado)
            If td Is Nothing OrElse td.Pilotes Is Nothing OrElse td.Pilotes.Count = 0 Then Continue For

            ' Rigidez y momento residual.
            Dim lambda = CalcularLambdaRigidez(td)
            d.Lambda_Rigidez = If(lambda < Double.MaxValue, lambda, 0)
            d.EsRigido = (lambda >= UMBRAL_LAMBDA)
            d.Beta_M = CalcularBetaM(lambda)

            ' Momento residual y flexo-compresión: resultados de ESTE dado
            ' (no del tipo, que lo comparten varios dados).
            d.CD_FlexoCompresion = 0
            d.M_Residual_X_Pilote = 0
            d.M_Residual_Y_Pilote = 0

            ' Punzonamiento por columna.
            Dim nombreTp = td.Pilotes.First().NombreTipoPilote
            Dim tp = contenedor.BuscarTipoPilote(nombreTp)
            If tp Is Nothing Then Continue For
            Dim rGeot = PiloteService.EvaluarDado(d, td, tp, contenedor)
            ' Punzonamiento: una columna, o cada columna del dado combinado con
            ' sus pilotes tributarios (peor C/D).
            d.CD_Punzonamiento = DadoCombinadoService.CDPunzonamiento(d, td, rGeot)

            ' Dado combinado: flexión y cortante como viga entre columnas.
            If d.EsCombinado() Then
                Dim rViga = DadoCombinadoService.EvaluarVigaCombinada(d, td, rGeot, contenedor)
                d.CD_Flexion_Combinado = rViga.CD_Flexion
                d.CD_Cortante_Combinado = rViga.CD_Cortante
            End If

            Dim rFlexo = EvaluarFlexoPilotes(d, td, rGeot, contenedor)
            d.M_Residual_X_Pilote = rFlexo.M_X_Pilote
            d.M_Residual_Y_Pilote = rFlexo.M_Y_Pilote
            d.CD_FlexoCompresion = rFlexo.CD_Minimo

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
