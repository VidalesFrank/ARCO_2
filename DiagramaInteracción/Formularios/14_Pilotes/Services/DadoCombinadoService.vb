Imports System.Linq

''' <summary>
''' Dado combinado: varios apoyos de ETABS sobre un mismo dado (2026-12-14).
'''
''' Modelo: el Dado conserva su apoyo propio como PRINCIPAL (punto de inserción,
''' TipoDado.ColumnaX/Y) y guarda los demás en Dado.ApoyosAgrupados. La posición
''' de cada apoyo en ejes del dado sale de sus coordenadas globales:
'''     local = (ColumnaX, ColumnaY) + R(−θ)·(X_apoyo − X_principal)
'''
''' Qué hace cada chequeo con varios apoyos (fase 1):
'''   · Pilotes: cabezal rígido con TODAS las cargas sumadas en el centroide del
'''     grupo, cada una con su P·e (PiloteService.FuerzasPilotesCombinacion).
'''   · Punzonamiento y STM: por columna, cada pilote asignado a la columna más
'''     cercana (área tributaria). Simplificación: no hay puntales entre columnas.
'''   · Flexión y cortante en una dirección: el dado como VIGA sobre el eje que
'''     une las dos columnas más alejadas, con las columnas como cargas y los
'''     pilotes como reacciones (EvaluarVigaCombinada). Cortante solo con el
'''     concreto (Vc = 0.17·√f'c·b·d), del lado seguro.
''' </summary>
Public Module DadoCombinadoService

    ''' <summary>Una columna que carga el dado, en ejes locales del dado.</summary>
    Public Class PuntoCarga
        Public Property Etiqueta As String = ""
        Public Property X As Double
        Public Property Y As Double
        Public Property LadoX As Double
        Public Property LadoY As Double
        ''' <summary>Giro de la columna respecto al dado [°].</summary>
        Public Property AnguloRel As Double
        Public Property EsPrincipal As Boolean
        Public Property Combinaciones As List(Of CombinacionDado)

        Public Function BuscarCombinacion(loadCase As String) As CombinacionDado
            If Combinaciones Is Nothing Then Return Nothing
            Return Combinaciones.FirstOrDefault(
                Function(c) String.Equals(c.LoadCase, loadCase, StringComparison.OrdinalIgnoreCase))
        End Function
    End Class

    ' ─── Geometría ──────────────────────────────────────────────────

    ''' <summary>
    ''' Centroide de referencia del dado en ejes locales: el del grupo de
    ''' pilotes (el que hace simétrico el reparto); sin pilotes, el del polígono.
    ''' </summary>
    Public Function CentroideDadoLocal(td As TipoDado) As Punto2D
        If td Is Nothing Then Return New Punto2D(0, 0)
        If td.Pilotes IsNot Nothing AndAlso td.Pilotes.Count > 0 Then
            Return DadoGeometria.CentroideGrupoPilotes(td.Pilotes)
        End If
        If td.Poligono IsNot Nothing AndAlso td.Poligono.Count >= 3 Then
            Return DadoGeometria.CentroidePoligono(td.Poligono)
        End If
        Return New Punto2D(0, 0)
    End Function

    ''' <summary>Centroide geométrico [m, global] de todas las columnas del dado.</summary>
    Public Function CentroideApoyosGlobal(dado As Dado) As Punto2D
        Dim xs As New List(Of Double) From {dado.X_Global}
        Dim ys As New List(Of Double) From {dado.Y_Global}
        If dado.ApoyosAgrupados IsNot Nothing Then
            xs.AddRange(dado.ApoyosAgrupados.Select(Function(a) a.X_Global))
            ys.AddRange(dado.ApoyosAgrupados.Select(Function(a) a.Y_Global))
        End If
        Return New Punto2D(xs.Average(), ys.Average())
    End Function

    ''' <summary>
    ''' Posición del apoyo PRINCIPAL en ejes locales del dado (el "punto de
    ''' inserción"). Única definición; la usan cargas, STM, punzonamiento y dibujos.
    '''   SegunTipo        (TipoDado.ColumnaX, ColumnaY)
    '''   CentradoEnApoyos C − R(−θ)·(G_apoyos − G_principal)
    '''   Manual           C − R(−θ)·(P_manual − G_principal)
    ''' con C = centroide de pilotes (local). En los dos últimos, el centroide de
    ''' pilotes queda sobre el punto global pedido, con el dado girado θ.
    ''' </summary>
    Public Function PuntoInsercion(dado As Dado, td As TipoDado) As Punto2D
        If td Is Nothing Then Return New Punto2D(0, 0)
        If dado Is Nothing OrElse dado.ModoInsercion = eInsercionDado.SegunTipo Then
            Return New Punto2D(td.ColumnaX, td.ColumnaY)
        End If
        Dim objetivo = If(dado.ModoInsercion = eInsercionDado.Manual,
                          New Punto2D(dado.CentroManual_X, dado.CentroManual_Y),
                          CentroideApoyosGlobal(dado))
        Dim c = CentroideDadoLocal(td)
        Dim dx = objetivo.X - dado.X_Global, dy = objetivo.Y - dado.Y_Global
        Dim rad = dado.AnguloPlanta * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Return New Punto2D(c.X - (dx * cs + dy * sn), c.Y - (-dx * sn + dy * cs))
    End Function

    ''' <summary>Posición global [m] del centroide de pilotes del dado, tal como está colocado.</summary>
    Public Function CentroDadoGlobal(dado As Dado, td As TipoDado) As Punto2D
        Dim c = CentroideDadoLocal(td)
        Return PosicionGlobal(dado, td, c.X, c.Y)
    End Function

    ''' <summary>Punto global (xg, yg) en ejes locales del dado.</summary>
    Public Function PosicionLocal(dado As Dado, td As TipoDado, xg As Double, yg As Double) As Punto2D
        Dim ins = PuntoInsercion(dado, td)
        Dim dx = xg - dado.X_Global, dy = yg - dado.Y_Global
        Dim rad = dado.AnguloPlanta * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Return New Punto2D(ins.X + dx * cs + dy * sn,
                           ins.Y - dx * sn + dy * cs)
    End Function

    ''' <summary>Punto local del dado en coordenadas globales (inversa de PosicionLocal).</summary>
    Public Function PosicionGlobal(dado As Dado, td As TipoDado, xl As Double, yl As Double) As Punto2D
        Dim ins = PuntoInsercion(dado, td)
        Dim dx = xl - ins.X, dy = yl - ins.Y
        Dim rad = dado.AnguloPlanta * Math.PI / 180.0
        Dim cs = Math.Cos(rad), sn = Math.Sin(rad)
        Return New Punto2D(dado.X_Global + dx * cs - dy * sn,
                           dado.Y_Global + dx * sn + dy * cs)
    End Function

    ''' <summary>Columnas que cargan el dado: el principal primero y luego los agrupados.</summary>
    Public Function PuntosDeCarga(dado As Dado, td As TipoDado) As List(Of PuntoCarga)
        Dim lista As New List(Of PuntoCarga)
        If dado Is Nothing OrElse td Is Nothing Then Return lista
        Dim ins = PuntoInsercion(dado, td)
        lista.Add(New PuntoCarga With {
            .Etiqueta = dado.JointLabel, .X = ins.X, .Y = ins.Y,
            .LadoX = td.LadoColumna_X, .LadoY = td.LadoColumna_Y,
            .AnguloRel = dado.AnguloColumnaRelativo(), .EsPrincipal = True,
            .Combinaciones = dado.Combinaciones})
        If dado.ApoyosAgrupados IsNot Nothing Then
            For Each ag In dado.ApoyosAgrupados
                Dim pos = PosicionLocal(dado, td, ag.X_Global, ag.Y_Global)
                lista.Add(New PuntoCarga With {
                    .Etiqueta = ag.JointLabel, .X = pos.X, .Y = pos.Y,
                    .LadoX = If(ag.LadoColumna_X > 0, ag.LadoColumna_X, td.LadoColumna_X),
                    .LadoY = If(ag.LadoColumna_Y > 0, ag.LadoColumna_Y, td.LadoColumna_Y),
                    .AnguloRel = ag.AnguloColumna - dado.AnguloPlanta,
                    .Combinaciones = ag.Combinaciones})
            Next
        End If
        Return lista
    End Function

    ''' <summary>
    ''' Combinaciones a recorrer en el dado: las del apoyo principal más las que
    ''' solo traen los agrupados (con carga 0 en el principal). Antes del
    ''' 2026-12-14 una combinación que el principal no tenía se ignoraba entera.
    ''' </summary>
    Public Function CombinacionesDelDado(dado As Dado) As List(Of CombinacionDado)
        Dim lista As New List(Of CombinacionDado)
        If dado Is Nothing Then Return lista
        Dim vistos As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each cb In dado.Combinaciones
            lista.Add(cb)
            vistos.Add(If(cb.LoadCase, ""))
        Next
        If dado.ApoyosAgrupados IsNot Nothing Then
            For Each ag In dado.ApoyosAgrupados
                For Each cb In ag.Combinaciones
                    If vistos.Add(If(cb.LoadCase, "")) Then
                        lista.Add(New CombinacionDado With {.LoadCase = cb.LoadCase})
                    End If
                Next
            Next
        End If
        Return lista
    End Function

    ''' <summary>
    ''' Fuerza horizontal total sobre el dado en una combinación [kN]:
    ''' √(ΣVX² + ΣVY²) de todas sus columnas (la magnitud no depende del giro).
    ''' </summary>
    Public Function CortanteHorizontal(dado As Dado, loadCase As String) As Double
        If dado Is Nothing Then Return 0
        Dim vx = 0.0, vy = 0.0
        Dim cb = dado.Combinaciones.FirstOrDefault(
            Function(c) String.Equals(c.LoadCase, loadCase, StringComparison.OrdinalIgnoreCase))
        If cb IsNot Nothing Then vx += cb.VX : vy += cb.VY
        If dado.ApoyosAgrupados IsNot Nothing Then
            For Each ag In dado.ApoyosAgrupados
                Dim c2 = ag.BuscarCombinacion(loadCase)
                If c2 IsNot Nothing Then vx += c2.VX : vy += c2.VY
            Next
        End If
        Return Math.Sqrt(vx * vx + vy * vy)
    End Function

    ''' <summary>Para cada pilote, índice de la columna más cercana (área tributaria).</summary>
    Public Function TributarioPorPilote(puntos As IList(Of PuntoCarga),
                                        pilotes As IList(Of PiloteService.ResumenPilote)) As Integer()
        Dim r(pilotes.Count - 1) As Integer
        For i = 0 To pilotes.Count - 1
            Dim mejor = Double.MaxValue
            For j = 0 To puntos.Count - 1
                Dim dd = (pilotes(i).X_Local - puntos(j).X) ^ 2 + (pilotes(i).Y_Local - puntos(j).Y) ^ 2
                If dd < mejor - 1.0E-12 Then mejor = dd : r(i) = j
            Next
        Next
        Return r
    End Function

    ''' <summary>Copia de un resultado con solo algunos pilotes (para STM/punzonamiento por columna).</summary>
    Public Function SubResultado(r As PiloteService.ResultadoDado,
                                 indices As IEnumerable(Of Integer)) As PiloteService.ResultadoDado
        Dim s As New PiloteService.ResultadoDado With {
            .Pu_Max_Compresion = r.Pu_Max_Compresion, .Pu_Min_Traccion = r.Pu_Min_Traccion,
            .Combo_Gob_Compresion = r.Combo_Gob_Compresion, .Combo_Gob_Traccion = r.Combo_Gob_Traccion,
            .CD_Compresion = r.CD_Compresion, .CD_Traccion = r.CD_Traccion}
        For Each i In indices
            s.PorPilote.Add(r.PorPilote(i))
        Next
        Return s
    End Function

    ''' <summary>
    ''' Punzonamiento de cada columna con sus pilotes tributarios; devuelve el
    ''' menor C/D (0 = no aplica). En un dado de un apoyo es el chequeo de siempre.
    ''' </summary>
    Public Function CDPunzonamiento(dado As Dado, td As TipoDado, r As PiloteService.ResultadoDado) As Double
        Dim puntos = PuntosDeCarga(dado, td)
        If Not dado.EsCombinado() Then
            Dim p0 = puntos(0)
            Return DadoChequeosService.EvaluarPunzonamientoEnPunto(td, r, p0.X, p0.Y, p0.LadoX, p0.LadoY, p0.AnguloRel).CD
        End If
        Dim trib = TributarioPorPilote(puntos, r.PorPilote)
        Dim cdMin = Double.MaxValue
        For j = 0 To puntos.Count - 1
            Dim jj = j
            Dim idx = Enumerable.Range(0, r.PorPilote.Count).Where(Function(i) trib(i) = jj).ToList()
            If idx.Count = 0 Then Continue For
            Dim p = puntos(j)
            Dim rp = DadoChequeosService.EvaluarPunzonamientoEnPunto(td, SubResultado(r, idx),
                                                                    p.X, p.Y, p.LadoX, p.LadoY, p.AnguloRel)
            If rp.CD > 0 AndAlso rp.CD < cdMin Then cdMin = rp.CD
        Next
        Return If(cdMin < Double.MaxValue, cdMin, 0)
    End Function

    ' ─── Viga entre columnas ────────────────────────────────────────

    Public Class ResultadoVigaCombinada
        ''' <summary>Eje de la viga (unitario, ejes locales del dado).</summary>
        Public Property EjeX As Double
        Public Property EjeY As Double
        Public Property Longitud As Double
        Public Property Ancho_b As Double
        Public Property D_Efectivo As Double
        Public Property DireccionBarras As String = ""
        Public Property Mu_Pos As Double
        Public Property Combo_Mu_Pos As String = ""
        Public Property Mu_Neg As Double
        Public Property Combo_Mu_Neg As String = ""
        Public Property Vu As Double
        Public Property Combo_Vu As String = ""
        Public Property As_Req_Inf_cm2 As Double
        Public Property As_Req_Sup_cm2 As Double
        Public Property As_Prov_Inf_cm2 As Double
        Public Property As_Prov_Sup_cm2 As Double
        Public Property PhiVc_kN As Double
        Public Property CD_Flexion As Double
        Public Property CD_Cortante As Double
        ''' <summary>Combinaciones que no traen todos los apoyos (el que falta cuenta 0).</summary>
        Public Property CombosIncompletos As Integer
        Public Property Advertencias As New List(Of String)
    End Class

    Private Const PHI_FLEXION As Double = 0.9
    Private Const PHI_CORTANTE As Double = 0.75

    ''' <summary>
    ''' Flexión y cortante del dado combinado como viga sobre el eje que une las
    ''' dos columnas más alejadas. Para cada combinación de diseño:
    '''   cargas    F_j  (FZ de cada columna, hacia abajo) en s_j
    '''   momentos  M_s,j = componente del momento de la columna que comprime +s
    '''   reacción  R_i  (fuerza del pilote, la del cabezal rígido) en s_i
    '''   peso      uniforme sobre el largo del dado (si se usa el peso estabilizante)
    '''   M(s) = Σ_izq R_i·(s − s_i) − Σ_izq F_j·(s − s_j) + Σ_izq M_s,j − w·ℓ·(s − s_min − ℓ/2)
    '''   V(s) = Σ_izq R_i − Σ_izq F_j − w·ℓ
    ''' M > 0 tracciona abajo (acero inferior), M &lt; 0 arriba (acero superior).
    ''' Flexión en las caras de columna y entre ellas; cortante a d de las caras.
    ''' </summary>
    Public Function EvaluarVigaCombinada(dado As Dado, td As TipoDado,
                                         r As PiloteService.ResultadoDado,
                                         contenedor As cPilotes) As ResultadoVigaCombinada
        Dim res As New ResultadoVigaCombinada()
        If dado Is Nothing OrElse td Is Nothing OrElse r Is Nothing Then Return res
        Dim puntos = PuntosDeCarga(dado, td)
        If puntos.Count < 2 OrElse r.PorPilote.Count = 0 Then Return res
        If td.Poligono Is Nothing OrElse td.Poligono.Count < 3 Then Return res

        ' Eje: las dos columnas más alejadas.
        Dim ia = 0, ib = 1, lMax = -1.0
        For a = 0 To puntos.Count - 1
            For b = a + 1 To puntos.Count - 1
                Dim dd = Math.Sqrt((puntos(b).X - puntos(a).X) ^ 2 + (puntos(b).Y - puntos(a).Y) ^ 2)
                If dd > lMax Then lMax = dd : ia = a : ib = b
            Next
        Next
        If lMax < 0.01 Then
            res.Advertencias.Add("Las columnas del dado combinado están en el mismo punto.")
            Return res
        End If
        Dim ux = (puntos(ib).X - puntos(ia).X) / lMax
        Dim uy = (puntos(ib).Y - puntos(ia).Y) / lMax
        Dim x0 = puntos(ia).X, y0 = puntos(ia).Y
        Dim sDe = Function(x As Double, y As Double) (x - x0) * ux + (y - y0) * uy
        Dim tDe = Function(x As Double, y As Double) -(x - x0) * uy + (y - y0) * ux
        res.EjeX = ux : res.EjeY = uy : res.Longitud = lMax

        Dim sMin = td.Poligono.Min(Function(v) sDe(v.X, v.Y))
        Dim sMax = td.Poligono.Max(Function(v) sDe(v.X, v.Y))
        res.Ancho_b = td.Poligono.Max(Function(v) tDe(v.X, v.Y)) - td.Poligono.Min(Function(v) tDe(v.X, v.Y))
        Dim d = Math.Max(0.01, td.Espesor - td.Recub_Inf)
        res.D_Efectivo = d

        Dim peso = PiloteService.PesoEstabilizante(td, contenedor)
        Dim w = If(sMax > sMin, peso / (sMax - sMin), 0.0)

        ' Columnas: posición en s y media huella a lo largo del eje.
        Dim angEje = Math.Atan2(uy, ux)
        Dim sCol = puntos.Select(Function(p) sDe(p.X, p.Y)).ToArray()
        Dim medio = puntos.Select(Function(p)
                                      Dim alfa = angEje - p.AnguloRel * Math.PI / 180.0
                                      Return 0.5 * (p.LadoX * Math.Abs(Math.Cos(alfa)) + p.LadoY * Math.Abs(Math.Sin(alfa)))
                                  End Function).ToArray()
        Dim sPil = r.PorPilote.Select(Function(p) sDe(p.X_Local, p.Y_Local)).ToArray()

        ' Secciones de flexión: malla a lo largo del dado + caras de columna,
        ' sin las que caen dentro de una columna.
        Dim secM As New List(Of Double)
        Const N As Integer = 80
        For k = 0 To N
            secM.Add(sMin + (sMax - sMin) * k / N)
        Next
        For j = 0 To puntos.Count - 1
            secM.Add(sCol(j) - medio(j)) : secM.Add(sCol(j) + medio(j))
        Next
        secM = secM.Where(Function(s0) s0 >= sMin AndAlso s0 <= sMax AndAlso
                              Not Enumerable.Range(0, puntos.Count).Any(
                                  Function(j) Math.Abs(s0 - sCol(j)) < medio(j) - 1.0E-9)).ToList()
        ' Secciones de cortante: a d de cada cara.
        Dim secV As New List(Of Double)
        For j = 0 To puntos.Count - 1
            secV.Add(sCol(j) - medio(j) - d) : secV.Add(sCol(j) + medio(j) + d)
        Next
        ' Una sección que cae dentro de otra columna no es sección de cortante
        ' (columnas a menos de d: ahí gobiernan punzonamiento y STM).
        secV = secV.Where(Function(s0) s0 > sMin AndAlso s0 < sMax AndAlso
                              Not Enumerable.Range(0, puntos.Count).Any(
                                  Function(j) Math.Abs(s0 - sCol(j)) <= medio(j) + 1.0E-9)).ToList()

        Dim mMax = 0.0, mMin = 0.0, vMax = 0.0
        For Each rc In r.PorCombinacion
            If rc.Fuerzas Is Nothing OrElse rc.Fuerzas.Length <> sPil.Length Then Continue For
            Dim F(puntos.Count - 1) As Double, Ms(puntos.Count - 1) As Double
            Dim incompleta = False
            For j = 0 To puntos.Count - 1
                Dim cb = puntos(j).BuscarCombinacion(rc.LoadCase)
                If cb Is Nothing Then incompleta = True : Continue For
                Dim mL = PiloteService.RotarMomentoAGlobalALocal(cb.MX, cb.MY, dado.AnguloPlanta)
                F(j) = cb.FZ
                Ms(j) = mL.Item2 * ux + mL.Item1 * uy
            Next
            If incompleta Then res.CombosIncompletos += 1

            For Each s0 In secM
                Dim m = 0.0
                For i = 0 To sPil.Length - 1
                    If sPil(i) < s0 Then m += rc.Fuerzas(i) * (s0 - sPil(i))
                Next
                For j = 0 To puntos.Count - 1
                    If sCol(j) < s0 Then m += -F(j) * (s0 - sCol(j)) + Ms(j)
                Next
                Dim ell = Math.Min(Math.Max(s0 - sMin, 0), sMax - sMin)
                m -= w * ell * (s0 - sMin - ell / 2)
                If m > mMax Then mMax = m : res.Combo_Mu_Pos = rc.LoadCase
                If m < mMin Then mMin = m : res.Combo_Mu_Neg = rc.LoadCase
            Next
            For Each s0 In secV
                Dim v = 0.0
                For i = 0 To sPil.Length - 1
                    If sPil(i) < s0 Then v += rc.Fuerzas(i)
                Next
                For j = 0 To puntos.Count - 1
                    If sCol(j) < s0 Then v -= F(j)
                Next
                v -= w * Math.Min(Math.Max(s0 - sMin, 0), sMax - sMin)
                If Math.Abs(v) > vMax Then vMax = Math.Abs(v) : res.Combo_Vu = rc.LoadCase
            Next
        Next
        res.Mu_Pos = mMax
        res.Mu_Neg = -mMin
        res.Vu = vMax
        If res.CombosIncompletos > 0 Then
            res.Advertencias.Add($"{res.CombosIncompletos} combinación(es) no están en todos los apoyos del dado: " &
                                 "el apoyo que no la trae cuenta como carga 0.")
        End If

        ' Acero en la dirección del eje de la viga (= dirección del Mu).
        ' Convención ARCO (2026-12-15): "NumBarras_Inf_X" = barras repartidas
        ' a lo largo del lado X = perpendiculares al eje X = paralelas al eje Y.
        ' La viga que va en X necesita acero paralelo al eje X → "NumBarras_Inf_Y".
        Dim enX = Math.Abs(ux) >= Math.Abs(uy)
        res.DireccionBarras = If(enX, "X", "Y")
        Dim nInf = If(enX, td.NumBarras_Inf_Y, td.NumBarras_Inf_X)
        Dim dInf = If(enX, td.Diametro_Barras_Inf_Y, td.Diametro_Barras_Inf_X)
        Dim nSup = If(enX, td.NumBarras_Sup_Y, td.NumBarras_Sup_X)
        Dim dSup = If(enX, td.Diametro_Barras_Sup_Y, td.Diametro_Barras_Sup_X)
        res.As_Prov_Inf_cm2 = If(nInf > 0, nInf * Funciones_00_Varias.AreaRefuerzo(dInf) / 100.0, 0)
        res.As_Prov_Sup_cm2 = If(nSup > 0, nSup * Funciones_00_Varias.AreaRefuerzo(dSup) / 100.0, 0)

        ' As = Mu / (φ·fy·0.9d)   [Mu kN·m → N·mm; fy MPa; d mm] → mm² → cm²
        Dim asReq = Function(mu As Double) If(mu > 0 AndAlso td.Fy > 0,
                                               mu * 1000000.0 / (PHI_FLEXION * td.Fy * 0.9 * d * 1000.0) / 100.0, 0.0)
        res.As_Req_Inf_cm2 = asReq(res.Mu_Pos)
        res.As_Req_Sup_cm2 = asReq(res.Mu_Neg)

        Dim cds As New List(Of Double)
        If res.As_Req_Inf_cm2 > 0.01 Then
            cds.Add(If(res.As_Prov_Inf_cm2 > 0, Math.Round(res.As_Prov_Inf_cm2 / res.As_Req_Inf_cm2, 2), 0.01))
        End If
        If res.As_Req_Sup_cm2 > 0.01 Then
            cds.Add(If(res.As_Prov_Sup_cm2 > 0, Math.Round(res.As_Prov_Sup_cm2 / res.As_Req_Sup_cm2, 2), 0.01))
        End If
        res.CD_Flexion = If(cds.Count > 0, cds.Min(), 0)

        ' Cortante en una dirección, solo concreto: φVc = 0.75·0.17·√f'c·b·d
        If td.Fc > 0 AndAlso res.Ancho_b > 0 Then
            res.PhiVc_kN = PHI_CORTANTE * 0.17 * Math.Sqrt(td.Fc) * res.Ancho_b * d * 1000.0
        End If
        If res.Vu > 0.01 AndAlso res.PhiVc_kN > 0 Then
            res.CD_Cortante = Math.Round(res.PhiVc_kN / res.Vu, 2)
        End If
        Return res
    End Function

    ' ─── Agrupar / desagrupar ───────────────────────────────────────

    ''' <summary>
    ''' Pasa los apoyos "otros" al dado del principal y los quita de la lista
    ''' de dados. Si alguno ya era combinado, sus agrupados también pasan.
    ''' </summary>
    Public Sub Agrupar(contenedor As cPilotes, principal As Dado, otros As IEnumerable(Of Dado))
        If contenedor Is Nothing OrElse principal Is Nothing OrElse otros Is Nothing Then Return
        For Each o In otros.ToList()
            If o Is principal Then Continue For
            principal.ApoyosAgrupados.Add(New ApoyoAgrupado With {
                .JointLabel = o.JointLabel, .SourceType = o.SourceType, .SourceName = o.SourceName,
                .X_Global = o.X_Global, .Y_Global = o.Y_Global, .Z_Base = o.Z_Base,
                .AnguloColumna = o.AnguloColumna,
                .NombreTipoDadoPrevio = o.NombreTipoDado, .NombreTipoPilaPrevio = o.NombreTipoPila,
                .Combinaciones = o.Combinaciones})
            If o.ApoyosAgrupados IsNot Nothing Then principal.ApoyosAgrupados.AddRange(o.ApoyosAgrupados)
            contenedor.Dados.Remove(o)
        Next
        ' Dado nuevo de varios apoyos: de entrada, centrado en ellos (reparto
        ' simétrico). El ingeniero lo mueve después si hace falta.
        If principal.EsCombinado() AndAlso principal.ModoInsercion = eInsercionDado.SegunTipo Then
            principal.ModoInsercion = eInsercionDado.CentradoEnApoyos
        End If
    End Sub

    ''' <summary>
    ''' Devuelve cada apoyo agrupado a su propio dado (con el tipo de dado que
    ''' tenía antes de agrupar). Devuelve los dados creados.
    ''' </summary>
    Public Function Desagrupar(contenedor As cPilotes, dado As Dado) As List(Of Dado)
        Dim nuevos As New List(Of Dado)
        If contenedor Is Nothing OrElse dado Is Nothing OrElse Not dado.EsCombinado() Then Return nuevos
        Dim pos = contenedor.Dados.IndexOf(dado)
        For Each ag In dado.ApoyosAgrupados
            Dim d As New Dado With {
                .JointLabel = ag.JointLabel, .SourceType = ag.SourceType, .SourceName = ag.SourceName,
                .X_Global = ag.X_Global, .Y_Global = ag.Y_Global, .Z_Base = ag.Z_Base,
                .AnguloColumna = ag.AnguloColumna, .AnguloPlanta = dado.AnguloPlanta,
                .NombreTipoDado = If(ag.NombreTipoDadoPrevio, ""), .NombreTipoPila = If(ag.NombreTipoPilaPrevio, ""),
                .Combinaciones = ag.Combinaciones}
            pos += 1
            contenedor.Dados.Insert(Math.Min(pos, contenedor.Dados.Count), d)
            nuevos.Add(d)
        Next
        dado.ApoyosAgrupados.Clear()
        If dado.ModoInsercion = eInsercionDado.CentradoEnApoyos Then dado.ModoInsercion = eInsercionDado.SegunTipo
        dado.CD_Flexion_Combinado = 0
        dado.CD_Cortante_Combinado = 0
        Return nuevos
    End Function

    ''' <summary>
    ''' Propone grupos: apoyos cuyos dados (ya colocados en planta) se tocan, o
    ''' cuyas columnas están a menos de distanciaMax. No cambia nada: solo
    ''' sugiere, el ingeniero decide.
    ''' </summary>
    Public Function SugerirGrupos(contenedor As cPilotes,
                                  Optional distanciaMax As Double = 2.0) As List(Of List(Of Dado))
        Dim dados = contenedor.Dados.ToList()
        Dim n = dados.Count
        Dim padre = Enumerable.Range(0, n).ToArray()
        Dim raiz As Func(Of Integer, Integer) = Nothing
        raiz = Function(i) If(padre(i) = i, i, raiz(padre(i)))

        Dim huellas = dados.Select(Function(d) HuellaGlobal(contenedor, d)).ToList()
        For a = 0 To n - 1
            For b = a + 1 To n - 1
                Dim dist = Math.Sqrt((dados(a).X_Global - dados(b).X_Global) ^ 2 +
                                     (dados(a).Y_Global - dados(b).Y_Global) ^ 2)
                Dim unir = dist <= distanciaMax OrElse PoligonosSeTocan(huellas(a), huellas(b))
                If unir Then
                    Dim ra = raiz(a), rb = raiz(b)
                    If ra <> rb Then padre(rb) = ra
                End If
            Next
        Next
        Return Enumerable.Range(0, n).GroupBy(Function(i) raiz(i)).
            Where(Function(g) g.Count() > 1).
            Select(Function(g) g.Select(Function(i) dados(i)).ToList()).ToList()
    End Function

    ''' <summary>Polígono del dado en coordenadas globales (vacío si no tiene tipo).</summary>
    Public Function HuellaGlobal(contenedor As cPilotes, d As Dado) As List(Of Punto2D)
        Dim td = contenedor.BuscarTipoDado(d.NombreTipoDado)
        If td Is Nothing OrElse td.Poligono Is Nothing OrElse td.Poligono.Count < 3 Then Return New List(Of Punto2D)
        Return td.Poligono.Select(Function(v) PosicionGlobal(d, td, v.X, v.Y)).ToList()
    End Function

    Private Function PoligonosSeTocan(a As List(Of Punto2D), b As List(Of Punto2D)) As Boolean
        If a.Count < 3 OrElse b.Count < 3 Then Return False
        If a.Any(Function(p) DadoGeometria.PuntoDentroPoligono(p, b)) Then Return True
        If b.Any(Function(p) DadoGeometria.PuntoDentroPoligono(p, a)) Then Return True
        For i = 0 To a.Count - 1
            Dim a1 = a(i), a2 = a((i + 1) Mod a.Count)
            For j = 0 To b.Count - 1
                If SegmentosSeCruzan(a1, a2, b(j), b((j + 1) Mod b.Count)) Then Return True
            Next
        Next
        Return False
    End Function

    Private Function SegmentosSeCruzan(p1 As Punto2D, p2 As Punto2D, q1 As Punto2D, q2 As Punto2D) As Boolean
        Dim cruz = Function(o As Punto2D, a As Punto2D, b As Punto2D) (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X)
        Dim d1 = cruz(q1, q2, p1), d2 = cruz(q1, q2, p2)
        Dim d3 = cruz(p1, p2, q1), d4 = cruz(p1, p2, q2)
        Return ((d1 > 0 AndAlso d2 < 0) OrElse (d1 < 0 AndAlso d2 > 0)) AndAlso
               ((d3 > 0 AndAlso d4 < 0) OrElse (d3 < 0 AndAlso d4 > 0))
    End Function

End Module
