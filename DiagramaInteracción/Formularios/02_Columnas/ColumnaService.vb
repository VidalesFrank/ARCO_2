Imports ARCO.Funciones_00_Varias

' Servicio de negocio del módulo Columnas — cálculos NSR-10 puros: cortante, confinamiento,
' ALR, diagrama de interacción biaxial (Bresler), distribución de barras, e índices de tablas
' ETABS (E17/E23). Renombrado desde Funciones_02_Columnas (agosto 2026) para alinear la
' arquitectura con VigaService / NervioService / PilaService.
Public Class ColumnaService
    Public Shared Function FuncionCortante(ByVal B As Single, ByVal H As Single, ByVal fc As Single, ByVal Fy As Single, ByVal s As Single,
                        ByVal Ref_Trans As String, ByVal Num_Ramas As Integer, ByVal Vu As Single, ByVal Pu As Single,
                        Optional ByVal AreaUser As Single = 0)

        Dim Revision(5)

        ' AreaUser > 0 cuando el usuario definió el área manualmente ("User")
        Dim Ass As Single = If(AreaUser > 0, AreaUser, AreaRefuerzo(Ref_Trans))
        Dim Ae As Single = B * (H - 0.04)
        Dim Vs As Single = 0.75 * Num_Ramas * Ass * Fy * (H - 0.04) / (s * 1000)
        Dim Vc0 As Single = 0.17 * 0.75 * Math.Sqrt(fc) * Ae * 1000                                                   'C.11-3
        Dim Vc1 As Single = 0.17 * 0.75 * (1 + (Pu / (14000 * Ae))) * Math.Sqrt(fc) * Ae * 1000                       'C.11-4
        Dim Vc2 As Single = 0.29 * Math.Sqrt(fc) * Ae * 1000 * Math.Sqrt(1 + (0.29 * Pu / Ae))                        'C.11-7
        Dim Vc As Single = Math.Min(Math.Max(Vc0, Vc1), Vc2)
        Dim Vn As Single = Vc + Vs
        Dim Fmax As Single = Vn / Vu

        Revision(1) = Math.Round(Vc, 2)
        Revision(2) = Math.Round(Vs, 2)
        Revision(3) = Math.Round(Vn, 2)
        Revision(4) = Math.Round(Vu, 2)
        Revision(5) = Math.Round(Fmax, 2)

        FuncionCortante = Revision

    End Function
    Public Shared Function FuncionConfinamiento(ByVal B As Single, ByVal H As Single, ByVal fc As Single, ByVal fy As Single, ByVal s As Single,
                                   ByVal Numero_Barra_Min_Long As String, ByVal Numero_Barra_Estribo As String, ByVal Disipacion As String)

        Dim bc As Single = B - 0.08
        Dim hc As Single = H - 0.08

        Dim Ag As Single = B * H
        Dim Ach As Single = bc * hc

        Dim Ash1 As Single = 0.2 * s * bc * fc * ((Ag / Ach) - 1) / fy
        Dim Ash2 As Single = 0.06 * s * bc * fc / fy

        Dim Db_Barra_Long As Single = DiametroRefuerzo(Numero_Barra_Min_Long)
        Dim As_Barra_Long As Single = AreaRefuerzo(Numero_Barra_Min_Long)

        Dim Db_Estribo As Single = DiametroRefuerzo(Numero_Barra_Estribo)
        Dim As_Estribo As Single = AreaRefuerzo(Numero_Barra_Estribo)

        Dim S0 As Single = Math.Min(Math.Min(Math.Min(8 * Db_Barra_Long, 16 * Db_Estribo), Math.Min(B, H) / 3), 0.15)
        Dim L0 As Single = Math.Max(Math.Max(2.3 / 6, Math.Max(B, H)), 0.5)

        If Disipacion = "DES" Then
            Ash1 = 0.3 * s * bc * fc * ((Ag / Ach) - 1) / fy
            Ash2 = 0.09 * s * bc * fc / fy

            S0 = Math.Min(Math.Min(Math.Min(B, H) / 4, Db_Barra_Long * 6), 0.15)
            L0 = Math.Max(2.3 / 6, 0.45)
        End If

        Dim Ash As Single = Math.Max(Ash1, Ash2) * 1000000
        Dim Cantidad_Ramas_Req As Single = Ash / As_Estribo

        Dim Resultados_Confinamiento(4)

        Resultados_Confinamiento(1) = Ash
        Resultados_Confinamiento(2) = Cantidad_Ramas_Req
        Resultados_Confinamiento(3) = S0
        Resultados_Confinamiento(4) = L0

        FuncionConfinamiento = Resultados_Confinamiento
    End Function

    Public Shared Function FuncionALR(ByVal B As Single, ByVal H As Single, ByVal fc As Single, ByVal Pu As Single)

        Dim Ag As Single = B * H
        FuncionALR = Pu / (Ag * fc * 1000)

    End Function

    ''' <summary>
    ''' Peor ALR calculado para una columna (máximo entre todas las combinaciones
    ''' de Lista_ALR). Sentinela 0 = sin cálculo, igual que el resto del módulo.
    ''' NSR-10 C.21.6.3.1 limita ALR a 0.30 para columnas; valores mayores no
    ''' cumplen el requerimiento de ductilidad DES.
    ''' </summary>
    Public Shared Function PeorALR(col As Columna) As Single
        If col Is Nothing OrElse col.Lista_ALR Is Nothing OrElse col.Lista_ALR.Count = 0 Then Return 0
        Dim vals = col.Lista_ALR.Where(Function(a) a IsNot Nothing AndAlso
                                           a.ALR > 0 AndAlso
                                           Not Single.IsInfinity(a.ALR) AndAlso
                                           Not Single.IsNaN(a.ALR)).
                                 Select(Function(a) a.ALR).ToList()
        If vals.Count = 0 Then Return 0
        Return vals.Max()
    End Function

    Public Shared Function ColumnasDiseno(ByVal Opcion As String)
        Dim Vector_Columnas(5)

        Dim Piso As Integer = 0
        Dim Label As Integer = 1
        Dim Seccion As Integer
        Dim Salto As Integer
        Dim As_Req As Integer

        If Opcion = "Frame" Then
            Seccion = 3
            Salto = 3
            As_Req = 10
        Else
            Seccion = 1
            Salto = 2
            As_Req = 9
        End If

        Vector_Columnas(0) = Piso
        Vector_Columnas(1) = Label
        Vector_Columnas(2) = Seccion
        Vector_Columnas(3) = Salto
        Vector_Columnas(4) = As_Req

        ColumnasDiseno = Vector_Columnas

    End Function

    ' Índices en el vector: 0=Piso, 1=Label, 2=Combinacion, 3=Salto, 4=P, 5=V2, 6=V3,
    '                       7=T, 8=M2, 9=M3, 10=StepType
    ' Formato ETABS E23. E17 tenía columnas desplazadas (sin UniqueName/StepType).
    Public Shared Function ColumnasFuerzas(ByVal Opcion As String)
        Dim Vector_Columnas(11)

        Dim Piso As Integer = 0
        Dim Label As Integer = 1
        Dim Combinacion As Integer
        Dim Salto As Integer
        Dim P As Integer
        Dim V2 As Integer
        Dim V3 As Integer
        Dim T As Integer
        Dim M2 As Integer
        Dim M3 As Integer
        Dim StepType As Integer

        If Opcion = "Frame" Then
            ' Element Forces - Columns (E23):
            ' Story(0) Column(1) UniqueName(2) OutputCase(3) CaseType(4) StepType(5) StepNum(6) Station(7) P(8) V2(9) V3(10) T(11) M2(12) M3(13)
            Combinacion = 3
            Salto = 3
            P = 8
            V2 = 9
            V3 = 10
            T = 11
            M2 = 12
            M3 = 13
            StepType = 5
        Else
            ' Pier Forces (E23):
            ' Story(0) Pier(1) OutputCase(2) CaseType(3) StepType(4) StepNum(5) Location(6) P(7) V2(8) V3(9) T(10) M2(11) M3(12)
            Combinacion = 2
            Salto = 2
            P = 7
            V2 = 8
            V3 = 9
            T = 10
            M2 = 11
            M3 = 12
            StepType = 4
        End If

        Vector_Columnas(0) = Piso
        Vector_Columnas(1) = Label
        Vector_Columnas(2) = Combinacion
        Vector_Columnas(3) = Salto
        Vector_Columnas(4) = P
        Vector_Columnas(5) = V2
        Vector_Columnas(6) = V3
        Vector_Columnas(7) = T
        Vector_Columnas(8) = M2
        Vector_Columnas(9) = M3
        Vector_Columnas(10) = StepType

        ColumnasFuerzas = Vector_Columnas

    End Function

    ''' <summary>
    ''' Escanea la fila 0 (encabezados) de una tabla ETABS de fuerzas y retorna un diccionario
    ''' nombre_canónico→índice_columna. Funciona con cualquier versión de ETABS (E17/E23) y con
    ''' tablas de 12 o 13 columnas según las cargas exportadas.
    ''' Claves garantizadas: Story, Label, OutputCase, P, V2, V3, T, M2, M3, StepType (-1 si ausente).
    ''' </summary>
    Public Shared Function IndicesColumnasFuerzas(Tabla As DataGridView) As Dictionary(Of String, Integer)
        Dim dict As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        dict("StepType") = -1

        If Tabla Is Nothing OrElse Tabla.Rows.Count = 0 Then Return dict

        For ci = 0 To Tabla.Columns.Count - 1
            Dim h As String = If(Tabla.Rows(0).Cells(ci).Value?.ToString().Trim(), "")
            Select Case h.ToUpperInvariant()
                Case "STORY"                          : dict("Story") = ci
                Case "PIER", "COLUMN", "ELEMENT"      : If Not dict.ContainsKey("Label") Then dict("Label") = ci
                Case "OUTPUT CASE", "LOAD CASE/COMBO" : dict("OutputCase") = ci
                Case "CASE TYPE"                      : dict("CaseType") = ci
                Case "STEP TYPE"                      : dict("StepType") = ci
                Case "STEP NUMBER"                    : dict("StepNumber") = ci
                Case "LOCATION", "STATION"            : dict("Location") = ci
                Case "P"                              : dict("P") = ci
                Case "V2"                             : dict("V2") = ci
                Case "V3"                             : dict("V3") = ci
                Case "T"                              : dict("T") = ci
                Case "M2"                             : dict("M2") = ci
                Case "M3"                             : dict("M3") = ci
            End Select
        Next
        Return dict
    End Function

    ''' <summary>
    ''' Escanea la fila 0 (encabezados) de una tabla ETABS de secciones y retorna un diccionario
    ''' nombre_canónico→índice_columna. Soporta E17 y E23 (con o sin columnas "File Name" / "Section in File").
    ''' Claves garantizadas: Name, Material, Depth, Width. Clave "Diameter" presente solo si existe columna circular.
    ''' </summary>
    Public Shared Function IndicesColumnasSecciones(Tabla As DataGridView) As Dictionary(Of String, Integer)
        Dim dict As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        ' Valores por defecto para formato E17: Name=0, Material=1, Depth=3, Width=4
        dict("Name") = 0
        dict("Material") = 1
        dict("Depth") = 3
        dict("Width") = 4
        If Tabla Is Nothing OrElse Tabla.Rows.Count = 0 Then Return dict
        For ci = 0 To Tabla.Columns.Count - 1
            Dim h As String = If(Tabla.Rows(0).Cells(ci).Value?.ToString().Trim(), "")
            Select Case h.ToUpperInvariant()
                Case "NAME"               : dict("Name") = ci
                Case "MATERIAL"           : dict("Material") = ci
                Case "DEPTH"              : dict("Depth") = ci
                Case "WIDTH"              : dict("Width") = ci
                Case "DIAMETER"           : dict("Diameter") = ci
            End Select
        Next
        Return dict
    End Function

    ''' <summary>Construye la clave de combinación canónica. Normaliza E17 ("Envolvente Min" → "Envolvente (Min)").</summary>
    Public Shared Function ConstruirClaveCombo(ByVal outputCase As String, ByVal stepType As String) As String
        If Not String.IsNullOrWhiteSpace(stepType) Then
            Return outputCase.Trim() & " (" & stepType.Trim() & ")"
        End If
        Dim t = outputCase.Trim()
        If t.EndsWith(" Max", StringComparison.OrdinalIgnoreCase) Then
            Return t.Substring(0, t.Length - 4).TrimEnd() & " (Max)"
        ElseIf t.EndsWith(" Min", StringComparison.OrdinalIgnoreCase) Then
            Return t.Substring(0, t.Length - 4).TrimEnd() & " (Min)"
        End If
        Return t
    End Function

    Public Shared Function ColumnasSecciones(ByVal Opcion As String)

        Dim Vector_Columnas(5)

        Dim Piso As Integer
        Dim Name As Integer
        Dim Material As Integer
        Dim B As Integer
        Dim H As Integer

        If Opcion = "Frame" Then
            Name = 0
            Material = 1
            B = 3
            H = 4
        Else
            Piso = 0
            Name = 1
            Material = 9
            B = 5
            H = 6
        End If

        Vector_Columnas(0) = Piso
        Vector_Columnas(1) = Name
        Vector_Columnas(2) = Material
        Vector_Columnas(3) = B
        Vector_Columnas(4) = H

        ColumnasSecciones = Vector_Columnas

    End Function

    Public Shared Sub FuncionColorCumple(ByVal Tabla As DataGridView, ByVal Fila As Integer, ByVal Columna As Integer, ByVal Opcion As String)

        If Opcion = "Cumple" Then
            Tabla.Rows(Fila).Cells(Columna).Style.BackColor = Color.FromArgb(198, 239, 206)
            Tabla.Rows(Fila).Cells(Columna).Style.ForeColor = Color.FromArgb(0, 97, 0)
        Else
            Tabla.Rows(Fila).Cells(Columna).Style.BackColor = Color.FromArgb(255, 199, 206)
            Tabla.Rows(Fila).Cells(Columna).Style.ForeColor = Color.FromArgb(156, 0, 6)
        End If

    End Sub


    ' Interpola φMn en el diagrama P-M a un Pu dado (convención diagrama: compresión positiva).
    ' Retorna 0 si Pu está fuera del rango del diagrama.
    Public Shared Function InterpolarMnEnPu(ByVal Lista_Phi_Pn As List(Of Single),
                                                ByVal Lista_Phi_Mn As List(Of Single),
                                                ByVal Pu As Single) As Single
        If Lista_Phi_Pn Is Nothing OrElse Lista_Phi_Pn.Count < 2 Then Return 0
        For i = 0 To Lista_Phi_Pn.Count - 2
            Dim P1 = Lista_Phi_Pn(i)
            Dim P2 = Lista_Phi_Pn(i + 1)
            If P1 >= Pu AndAlso Pu >= P2 Then
                Dim dP = P1 - P2
                If Math.Abs(dP) < 0.001 Then Return Lista_Phi_Mn(i)
                Dim t = (P1 - Pu) / dP
                Return Lista_Phi_Mn(i) + t * (Lista_Phi_Mn(i + 1) - Lista_Phi_Mn(i))
            End If
        Next
        Return 0
    End Function

    ' Adapta Lista_Detalles_Refuerzo a List(Of RefuerzoSimple) para el diagrama.
    ' intercambiarXY=True produce la lista para el eje débil (M2).
    Public Shared Function AdaptarRefuerzoDI(
        ByVal lista As List(Of Tramo_Columna.Detalles_Refuerzo_Longitudinal),
        ByVal intercambiarXY As Boolean) As List(Of RefuerzoSimple)

        Dim ref As New List(Of RefuerzoSimple)
        If lista Is Nothing Then Return ref
        Dim idx As Integer = 0
        For Each b In lista
            Dim cx = If(intercambiarXY, b.Coordenada_Y, b.Coordenada_X)
            Dim cy = If(intercambiarXY, b.Coordenada_X, b.Coordenada_Y)
            ref.Add(New RefuerzoSimple(idx, "", b.Db / 1000.0F, b.Asb, cx, cy))
            idx += 1
        Next
        Return ref
    End Function

    ' Genera diagramas P-M biaxiales (M3 eje fuerte, M2 eje débil) y verifica
    ' todas las combinaciones del tramo usando interacción lineal (Bresler α=1).
    ' fy y Es en MPa. Estacion = "Top" o "Bottom".
    ' Retorna True si los diagramas se calcularon, False si no hay refuerzo.
    Public Shared Function FuncionDiagramaColumna(
        ByVal tramo As Tramo_Columna,
        ByVal fy As Single,
        ByVal Es As Single,
        ByVal estacion As String,
        Optional ByVal combosDiseno As IEnumerable(Of String) = Nothing) As Boolean

        Dim barras As List(Of Tramo_Columna.Detalles_Refuerzo_Longitudinal)
        If tramo.Distribucion_Personalizada AndAlso tramo.Lista_Barras_Seccion.Count > 0 Then
            ' Convertir Barra_Seccion → Detalles_Refuerzo_Longitudinal
            Dim temp As New List(Of Tramo_Columna.Detalles_Refuerzo_Longitudinal)
            For Each bs In tramo.Lista_Barras_Seccion
                Dim d As New Tramo_Columna.Detalles_Refuerzo_Longitudinal
                d.Asb = bs.Asb : d.Db = bs.Db * 1000.0F
                d.Coordenada_X = bs.X : d.Coordenada_Y = bs.Y
                temp.Add(d)
            Next
            barras = temp
        ElseIf estacion = "Top" Then
            barras = tramo.Lista_Detalles_Refuerzo_Top
        Else
            barras = tramo.Lista_Detalles_Refuerzo_Bottom
        End If

        If barras Is Nothing OrElse barras.Count = 0 Then Return False

        Dim B = tramo.B_Plano
        Dim H = tramo.H_Plano
        Dim fc = tramo.fc

        ' M3 (eje fuerte, bending en H): width=B, depth=H, barras con coords originales
        Dim refM3 = AdaptarRefuerzoDI(barras, False)
        Dim diM3 = Funcion_Diagrama_Interaccion(B, H, refM3, fc, fy, Es, 0)

        ' M2 (eje débil, bending en B): width=H, depth=B, barras con X↔Y
        Dim refM2 = AdaptarRefuerzoDI(barras, True)
        Dim diM2 = Funcion_Diagrama_Interaccion(H, B, refM2, fc, fy, Es, 0)

        ' Guardar curvas en el tramo
        tramo.Lista_DI_M3_Phi = diM3.Item1
        tramo.Lista_DI_M3_P_Phi = diM3.Item2
        tramo.Lista_DI_Mn_M3 = diM3.Item3
        tramo.Lista_DI_Pn_M3 = diM3.Item4

        tramo.Lista_DI_M2_Phi = diM2.Item1
        tramo.Lista_DI_M2_P_Phi = diM2.Item2
        tramo.Lista_DI_Mn_M2 = diM2.Item3
        tramo.Lista_DI_Pn_M2 = diM2.Item4

        ' Verificar combinaciones de diseño (Bresler lineal)
        Dim maxDC As Single = 0
        Dim comboGob As String = ""
        Dim combosAEvaluar = If(combosDiseno IsNot Nothing AndAlso combosDiseno.Any(),
                                tramo.Lista_Combinaciones.Where(Function(c) combosDiseno.Contains(c.Name)).ToList(),
                                tramo.Lista_Combinaciones)
        For Each combo In combosAEvaluar
            ' Convención diagrama: compresión positiva (ETABS: compresión negativa)
            Dim Pu_dia As Single = -combo.P
            Dim M3u = Math.Abs(combo.M3)
            Dim M2u = Math.Abs(combo.M2)

            Dim phiMn3 = InterpolarMnEnPu(tramo.Lista_DI_M3_P_Phi, tramo.Lista_DI_M3_Phi, Pu_dia)
            Dim phiMn2 = InterpolarMnEnPu(tramo.Lista_DI_M2_P_Phi, tramo.Lista_DI_M2_Phi, Pu_dia)

            Dim DC As Single = 0
            If phiMn3 > 0.001 Then DC += M3u / phiMn3
            If phiMn2 > 0.001 Then DC += M2u / phiMn2

            If DC > maxDC Then
                maxDC = DC
                comboGob = combo.Name
                tramo.Pu_Gob_DI = combo.P
                tramo.M3u_Gob_DI = combo.M3
                tramo.M2u_Gob_DI = combo.M2
            End If
        Next

        tramo.F_Interaccion = Math.Round(maxDC, 3)
        tramo.Combo_Gobernante_DI = comboGob
        Return True
    End Function

    ' Distribución uniforme: N barras igualmente espaciadas en el perímetro de la zona de
    ' recubrimiento. Parte de la esquina superior-izquierda y avanza en sentido horario.
    ' Retorna coords(0..N-1, 1..2) donde (i,1)=X, (i,2)=Y en metros.
    Public Shared Function DistribuirBarrasPerimetro(B As Single, H As Single, N As Integer) As Single(,)
        Dim coords(Math.Max(N - 1, 0), 2) As Single
        If N <= 0 OrElse B <= 0.1F OrElse H <= 0.1F Then Return coords
        Dim Bci = B / 2.0F - 0.05F   ' medio ancho libre (centro a borde)
        Dim Hci = H / 2.0F - 0.05F   ' medio alto libre
        Dim Lx = 2.0F * Bci           ' longitud cara horizontal
        Dim Ly = 2.0F * Hci           ' longitud cara vertical
        Dim perim = 2.0F * (Lx + Ly)
        Dim s = perim / N
        For i = 0 To N - 1
            Dim d = CSng(i) * s
            Dim x, y As Single
            If d < Lx Then                           ' cara superior (izq→der)
                x = -Bci + d : y = Hci
            ElseIf d < Lx + Ly Then                  ' cara derecha (arr→abj)
                x = Bci : y = Hci - (d - Lx)
            ElseIf d < 2.0F * Lx + Ly Then           ' cara inferior (der→izq)
                x = Bci - (d - Lx - Ly) : y = -Hci
            Else                                      ' cara izquierda (abj→arr)
                x = -Bci : y = -Hci + (d - 2.0F * Lx - Ly)
            End If
            coords(i, 1) = x : coords(i, 2) = y
        Next
        Return coords
    End Function

    ' Distribuye N barras garantizando una en cada esquina y el resto repartido
    ' proporcionalmente en los 4 lados según la longitud de cada cara.
    ' Retorna coords(0..N-1, 1..2) donde (i,1)=X, (i,2)=Y en metros.
    Public Shared Function DistribuirBarrasConEsquinas(B As Single, H As Single, N As Integer) As Single(,)
        If N < 4 Then N = 4
        Dim coords(N - 1, 2) As Single
        If B <= 0.1F OrElse H <= 0.1F Then Return coords

        Dim Bci = B / 2.0F - 0.05F   ' medio ancho libre
        Dim Hci = H / 2.0F - 0.05F   ' medio alto libre
        Dim Lx = 2.0F * Bci           ' longitud cara horizontal (B)
        Dim Ly = 2.0F * Hci           ' longitud cara vertical (H)

        ' Barras intermedias (sin esquinas): repartir en pares por proporción de cara
        Dim nRem As Integer = N - 4
        Dim nL As Integer = 0   ' intermedias por cara vertical (H)
        Dim nC As Integer = 0   ' intermedias por cara horizontal (B)
        If nRem > 0 Then
            Dim nPares As Integer = nRem \ 2
            nL = CInt(Math.Round(CDbl(nPares) * Ly / (Lx + Ly)))
            nC = nPares - nL
        End If

        Dim idx As Integer = 0

        ' 4 esquinas
        coords(idx, 1) = -Bci : coords(idx, 2) =  Hci : idx += 1  ' sup-izq
        coords(idx, 1) =  Bci : coords(idx, 2) =  Hci : idx += 1  ' sup-der
        coords(idx, 1) =  Bci : coords(idx, 2) = -Hci : idx += 1  ' inf-der
        coords(idx, 1) = -Bci : coords(idx, 2) = -Hci : idx += 1  ' inf-izq

        ' Intermedias cara superior e inferior (B direction)
        For k = 1 To nC
            Dim xPos = CSng(-Bci + k * 2.0F * Bci / (nC + 1))
            coords(idx, 1) = xPos : coords(idx, 2) =  Hci : idx += 1
            coords(idx, 1) = xPos : coords(idx, 2) = -Hci : idx += 1
        Next

        ' Intermedias cara izquierda y derecha (H direction)
        For k = 1 To nL
            Dim yPos = CSng(-Hci + k * 2.0F * Hci / (nL + 1))
            coords(idx, 1) = -Bci : coords(idx, 2) = yPos : idx += 1
            coords(idx, 1) =  Bci : coords(idx, 2) = yPos : idx += 1
        Next

        ' Si N era impar (inusual), barra extra al centro de la cara superior
        Do While idx < N
            coords(idx, 1) = 0 : coords(idx, 2) = Hci : idx += 1
        Loop

        Return coords
    End Function

    ' =========================================================
    '  SECCIONES CIRCULARES — geometría, cortante, confinamiento, DI
    ' =========================================================

    ' Distribuye N barras en corona circular. Radio = D/2 - recub.
    ' Retorna coords(0..N-1, 1..2) donde (i,1)=X, (i,2)=Y en metros, centradas en (0,0).
    Public Shared Function DistribuirBarrasEnCirculo(D As Single, recub As Single, N As Integer) As Single(,)
        Dim coords(Math.Max(N - 1, 0), 2) As Single
        If N <= 0 OrElse D <= 0.05F Then Return coords
        Dim Rb As Single = D / 2.0F - recub
        For i = 0 To N - 1
            Dim ang As Double = 2 * Math.PI * i / N + Math.PI / 2   ' arranca en la corona superior
            coords(i, 1) = CSng(Rb * Math.Cos(ang))
            coords(i, 2) = CSng(Rb * Math.Sin(ang))
        Next
        Return coords
    End Function

    ' Retorna la designación de la barra predominante en el refuerzo longitudinal.
    Private Shared Function BarraDominante(ref As Tramo_Columna.Refuerzo_Longitudinal) As String
        If ref.Barras_10 > 0 Then Return "#10"
        If ref.Barras_8 > 0 Then Return "#8"
        If ref.Barras_7 > 0 Then Return "#7"
        If ref.Barras_6 > 0 Then Return "#6"
        If ref.Barras_5 > 0 Then Return "#5"
        If ref.Barras_4 > 0 Then Return "#4"
        If ref.Barras_3 > 0 Then Return "#3"
        Return "#2"
    End Function

    ' Cortante para sección circular. bw = D, d = 0.8·D.
    ' La espiral (o estribo circular) aporta 2 ramas al plano de corte.
    ' Devuelve Revision(5): (1)=φVc, (2)=φVs, (3)=φVn, (4)=Vu_max, (5)=φVn/Vu.
    Public Shared Function FuncionCortanteCircular(ByVal D As Single, ByVal fc As Single, ByVal Fy As Single,
                                                   ByVal s As Single, ByVal Ref_Trans As String,
                                                   ByVal Vu2 As Single, ByVal Vu3 As Single, ByVal Pu As Single,
                                                   Optional ByVal AreaUser As Single = 0)
        Dim Revision(5)
        ' AreaUser > 0 cuando el usuario definió el área manualmente ("User")
        Dim Asp As Single = If(AreaUser > 0, AreaUser, AreaRefuerzo(Ref_Trans))
        Dim d_ef As Single = 0.8F * D
        Dim Ag As Single = CSng(Math.PI * D ^ 2 / 4)
        Dim Ae As Single = D * d_ef

        Dim Vc0 As Single = 0.17F * 0.75F * CSng(Math.Sqrt(fc)) * Ag * 1000
        Dim Vc1 As Single = 0.17F * 0.75F * (1 + Pu / (14000 * Ag)) * CSng(Math.Sqrt(fc)) * Ae * 1000
        Dim Vc As Single = Math.Min(Vc1, Vc0)
        Dim Vs As Single = 0.75F * 2 * Asp * Fy * d_ef / (s * 1000)
        Dim Vn As Single = Vc + Vs
        Dim Vu As Single = Math.Max(Vu2, Vu3)
        Dim Fmax As Single = If(Vu > 0.001F, Vn / Vu, 100.0F)

        Revision(1) = Math.Round(Vc, 2)
        Revision(2) = Math.Round(Vs, 2)
        Revision(3) = Math.Round(Vn, 2)
        Revision(4) = Math.Round(Vu, 2)
        Revision(5) = Math.Round(Fmax, 2)
        FuncionCortanteCircular = Revision
    End Function

    ' Confinamiento para columna circular (NSR-10 C.7.10.4.3 / C.21.4.4 / C.21.6.4.1).
    ' TipoTransversal = "Espiral"       → ρs_req = max(ρs_a, ρs_b)  con ρs_a=0.45(Ag/Ach-1)fc/fy
    ' TipoTransversal = "Estribo cerrado" → ρs_req = ρs_b solo  (sin término Ag/Ach)
    ' Devuelve Revision(4): (1)=Asp_req (mm²), (2)=1, (3)=s0_max (m), (4)=L0 (m).
    Public Shared Function FuncionConfinamientoCircular(ByVal D As Single, ByVal fc As Single, ByVal fy As Single,
                                                        ByVal s As Single, ByVal Numero_Barra_Min_Long As String,
                                                        ByVal Numero_Barra_Estribo As String, ByVal Disipacion As String,
                                                        Optional ByVal TipoTransversal As String = "Espiral")
        Dim recub As Single = 0.04F
        Dim Dc As Single = D - 2 * recub
        Dim Ag As Single = CSng(Math.PI * D ^ 2 / 4)
        Dim Ach As Single = CSng(Math.PI * Dc ^ 2 / 4)

        Dim Db_Long As Single = DiametroRefuerzo(Numero_Barra_Min_Long)

        ' ρs_a: solo aplica para espiral (NSR-10 C.7.10.4.3)
        Dim rhoS_a As Single = If(TipoTransversal = "Espiral", 0.45F * (Ag / Ach - 1) * fc / fy, 0.0F)
        ' NSR-10: DMO C.21.4.4 → ρs_min = 0.08·f'c/fy; DES C.21.6.4 → 0.12·f'c/fy
        Dim rhoS_b As Single = If(Disipacion = "DES", 0.12F, 0.08F) * fc / fy
        Dim rhoS_req As Single = Math.Max(rhoS_a, rhoS_b)

        ' Asp_req = ρs_req · Dc · s / 4   [m²] → mm²
        Dim Asp_req As Single = rhoS_req * Dc * s / 4 * 1000000

        Dim S0 As Single = CSng(Math.Min(Math.Min(D / 4, 6 * Db_Long), 0.15))
        Dim L0 As Single = CSng(Math.Max(Math.Max(2.3 / 6, D), 0.5))

        If Disipacion = "DES" Then
            S0 = CSng(Math.Min(Math.Min(D / 4, 6 * Db_Long), 0.1))
            L0 = CSng(Math.Max(2.3 / 6, 0.45))
        End If

        Dim Resultado(4)
        Resultado(1) = CSng(Math.Round(Asp_req, 1))
        Resultado(2) = 1.0F
        Resultado(3) = S0
        Resultado(4) = L0
        FuncionConfinamientoCircular = Resultado
    End Function

    Public Shared Function FuncionALRCircular(ByVal D As Single, ByVal fc As Single, ByVal Pu As Single) As Single
        Dim Ag As Single = CSng(Math.PI * D ^ 2 / 4)
        Return Pu / (Ag * fc * 1000)
    End Function

    ' Genera el diagrama de interacción para sección circular (reutiliza PilaService)
    ' y evalúa todas las combinaciones de diseño (Bresler lineal). Isótropo: M3 = M2.
    ' Retorna True si el diagrama se calculó, False si no hay refuerzo.
    Public Shared Function FuncionDiagramaColumnaCircular(
        ByVal tramo As Tramo_Columna,
        ByVal fy As Single,
        ByVal Es As Single,
        ByVal estacion As String,
        Optional ByVal combosDiseno As IEnumerable(Of String) = Nothing) As Boolean

        Dim refuerzo = If(estacion = "Top", tramo.Refuerzo_Col_Top, tramo.Refuerzo_Col_Bottom)
        Dim nBarras As Integer = If(estacion = "Top", tramo.Cantidad_Barras_Top, tramo.Cantidad_Barras_Bottom)
        If nBarras = 0 Then Return False

        Dim barra As String = BarraDominante(refuerzo)
        Dim D As Single = tramo.Diametro
        Dim recub As Single = 0.05F   ' recubrimiento al centroide de barra longitudinal (m)

        ' φ y tope según el transversal del tramo (Espiral / Estribos), que ya
        ' elige el usuario en Columnas. Hasta 2026-11-28 iba siempre con estribos.
        Dim espiral As Boolean = (tramo.TipoTransversal = "Espiral")   ' sin dato → estribos (lado seguro)
        Dim res = PilaService.DiagramaInteraccionCircular(D, recub, barra, 0, nBarras, tramo.fc, Es, 0.003F, fy, espiral)

        Dim nPts As Integer = CInt(res(1, 5))
        If nPts < 2 Then Return False

        Dim phiP As New List(Of Single)
        Dim phiMn As New List(Of Single)
        Dim Pn As New List(Of Single)
        Dim Mn As New List(Of Single)

        For k = 1 To nPts
            phiP.Add(CSng(res(k, 3)))
            phiMn.Add(CSng(res(k, 4)))
            Pn.Add(CSng(res(k, 1)))
            Mn.Add(CSng(res(k, 2)))
        Next

        ' Circular isótropo: M3 = M2
        tramo.Lista_DI_M3_P_Phi = phiP
        tramo.Lista_DI_M3_Phi = phiMn
        tramo.Lista_DI_Pn_M3 = Pn
        tramo.Lista_DI_Mn_M3 = Mn
        tramo.Lista_DI_M2_P_Phi = phiP.ToList()
        tramo.Lista_DI_M2_Phi = phiMn.ToList()
        tramo.Lista_DI_Pn_M2 = Pn.ToList()
        tramo.Lista_DI_Mn_M2 = Mn.ToList()

        ' Verificar combinaciones de diseño (Bresler lineal)
        Dim maxDC As Single = 0
        Dim comboGob As String = ""
        Dim combosAEvaluar = If(combosDiseno IsNot Nothing AndAlso combosDiseno.Any(),
                                tramo.Lista_Combinaciones.Where(Function(c) combosDiseno.Contains(c.Name)).ToList(),
                                tramo.Lista_Combinaciones)
        For Each combo In combosAEvaluar
            Dim Pu_dia As Single = -combo.P
            Dim Mu As Single = CSng(Math.Sqrt(combo.M3 ^ 2 + combo.M2 ^ 2))
            Dim phiMn_at_Pu As Single = InterpolarMnEnPu(phiP, phiMn, Pu_dia)
            Dim DC As Single = 0
            If phiMn_at_Pu > 0.001F Then DC = Mu / phiMn_at_Pu
            If DC > maxDC Then
                maxDC = DC
                comboGob = combo.Name
                tramo.Pu_Gob_DI = combo.P
                tramo.M3u_Gob_DI = combo.M3
                tramo.M2u_Gob_DI = combo.M2
            End If
        Next

        tramo.F_Interaccion = Math.Round(maxDC, 3)
        tramo.Combo_Gobernante_DI = comboGob
        Return True
    End Function

    Public Shared Function CoordenadasBarras(ByVal B As Single, ByVal H As Single, ByVal Cantidad As Integer, ByVal Cantidad_Corto As Integer, ByVal Cantidad_Largo As Integer)

        Dim Perimetro As Single = (B - 2 * 0.05) * 2 + (H - 2 * 0.05) * 2
        Dim Dist_Barras As Single = Perimetro / Cantidad

        Dim Bc As Single = B - 0.1
        Dim Hc As Single = H - 0.1

        Dim Lista_Coordendas(Cantidad, 2)

        Lista_Coordendas(0, 1) = 0.05 - B / 2
        Lista_Coordendas(0, 2) = H / 2 - 0.05
        Lista_Coordendas(1, 1) = B / 2 - 0.05
        Lista_Coordendas(1, 2) = H / 2 - 0.05
        Lista_Coordendas(2, 1) = 0.05 - B / 2
        Lista_Coordendas(2, 2) = 0.05 - H / 2
        Lista_Coordendas(3, 1) = B / 2 - 0.05
        Lista_Coordendas(3, 2) = 0.05 - H / 2

        For i = 0 To Cantidad_Corto - 1
            Lista_Coordendas(4 + i, 1) = Bc * ((i + 1) / (Cantidad_Corto + 1) - 0.5)
            Lista_Coordendas(4 + i, 2) = Hc / 2
        Next
        For i = 0 To Cantidad_Corto - 1
            Lista_Coordendas(4 + Cantidad_Corto + i, 1) = Bc * ((i + 1) / (Cantidad_Corto + 1) - 0.5)
            Lista_Coordendas(4 + Cantidad_Corto + i, 2) = -1 * Hc / 2
        Next
        For i = 0 To Cantidad_Largo - 1
            Lista_Coordendas(4 + 2 * Cantidad_Corto + i, 1) = -1 * Bc / 2
            Lista_Coordendas(4 + 2 * Cantidad_Corto + i, 2) = Hc * ((i + 1) / (Cantidad_Largo + 1) - 0.5)
        Next
        For i = 0 To Cantidad_Largo - 1
            Lista_Coordendas(4 + 2 * Cantidad_Corto + Cantidad_Largo + i, 1) = Bc / 2
            Lista_Coordendas(4 + 2 * Cantidad_Corto + Cantidad_Largo + i, 2) = Hc * ((i + 1) / (Cantidad_Largo + 1) - 0.5)
        Next

        CoordenadasBarras = Lista_Coordendas
    End Function

    ' =====================================================================
    ' FLEXO-COMPRESIÓN — ENVOLVENTE
    ' =====================================================================
    ' Criterio del equipo (NO NSR-10 estricto): el tramo cumple si cualquiera
    ' de los dos chequeos pasa. Esto cubre casos donde el acero por diseño
    ' uniaxial es suficiente aunque la interacción biaxial de Bresler para
    ' la combinación P-M3-M2 particular no cierre, y viceversa.
    '
    '   - Biaxial: 1 / F_Interaccion → Bresler P-M3-M2 real de la sección.
    '   - Rel. aceros: peor entre F_Flexo_Top y F_Flexo_Bottom = As_Col / As_Req
    '     (ETABS calculó As_Req por diseño uniaxial por dirección).
    '
    ' Las tres funciones devuelven 0 cuando no hay valor disponible (sentinela
    ' "sin cálculo" consistente con el resto del módulo).
    ' =====================================================================
    Public Shared Function CDFlexoBiaxial(tr As Tramo_Columna) As Single
        If tr Is Nothing Then Return 0
        If tr.F_Interaccion <= 0 Then Return 0
        If Single.IsInfinity(tr.F_Interaccion) OrElse Single.IsNaN(tr.F_Interaccion) Then Return 0
        Return 1.0F / tr.F_Interaccion
    End Function

    Public Shared Function CDFlexoAceros(tr As Tramo_Columna) As Single
        If tr Is Nothing Then Return 0
        Dim t As Single = tr.F_Flexo_Top
        Dim b As Single = tr.F_Flexo_Bottom
        If Single.IsInfinity(t) OrElse Single.IsNaN(t) Then t = 0
        If Single.IsInfinity(b) OrElse Single.IsNaN(b) Then b = 0
        If t <= 0 AndAlso b <= 0 Then Return 0
        If t > 0 AndAlso b > 0 Then Return Math.Min(t, b)
        Return Math.Max(t, b)
    End Function

    Public Shared Function CDFlexoEnvolvente(tr As Tramo_Columna) As Single
        Dim bi = CDFlexoBiaxial(tr)
        Dim ar = CDFlexoAceros(tr)
        If bi <= 0 AndAlso ar <= 0 Then Return 0
        Return Math.Max(bi, ar)
    End Function

    ''' <summary>
    ''' Nombre del criterio que gobierna la envolvente ("Bresler biaxial" o
    ''' "Rel. aceros"). Vacío cuando ninguno aportó valor.
    ''' </summary>
    Public Shared Function CriterioFlexoGobernante(tr As Tramo_Columna) As String
        Dim bi = CDFlexoBiaxial(tr)
        Dim ar = CDFlexoAceros(tr)
        If bi <= 0 AndAlso ar <= 0 Then Return ""
        If bi >= ar Then Return "Bresler biaxial"
        Return "Rel. aceros"
    End Function

    ''' <summary>
    ''' Peor envolvente de flexo-compresión entre todos los tramos de la columna.
    ''' Usada en Form_Graficos para graficar C/D por columna. Devuelve 0 si
    ''' ningún tramo tiene valor calculado.
    ''' </summary>
    Public Shared Function PeorCDFlexoColumna(c As Columna) As Single
        If c Is Nothing OrElse c.Lista_Tramos_Columnas Is Nothing OrElse c.Lista_Tramos_Columnas.Count = 0 Then Return 0
        Dim peor As Single = Single.MaxValue
        Dim visto As Boolean = False
        For Each tr In c.Lista_Tramos_Columnas
            Dim cd = CDFlexoEnvolvente(tr)
            If cd <= 0 Then Continue For
            visto = True
            If cd < peor Then peor = cd
        Next
        Return If(visto, peor, 0.0F)
    End Function

    ''' <summary>
    ''' Mínimo C/D entre los dos ejes de cortante del tramo. Descarta 99 (sentinela
    ''' "no aplica" usada por el módulo). 0 = sin cálculo.
    ''' </summary>
    Public Shared Function CDCortanteTramo(tr As Tramo_Columna) As Single
        If tr Is Nothing Then Return 0
        Dim valores As New List(Of Single)
        If tr.F_Cortante_2 > 0 AndAlso tr.F_Cortante_2 < 99 Then valores.Add(tr.F_Cortante_2)
        If tr.F_Cortante_3 > 0 AndAlso tr.F_Cortante_3 < 99 Then valores.Add(tr.F_Cortante_3)
        If valores.Count = 0 Then Return 0
        Return valores.Min()
    End Function

    ''' <summary>
    ''' Peor C/D del tramo combinando flexo-compresión (envolvente) + cortante.
    ''' ALR no mezcla porque su escala es invertida (menor es mejor). 0 = sin cálculo.
    ''' </summary>
    Public Shared Function PeorCDGlobalTramo(tr As Tramo_Columna) As Single
        Dim valores As New List(Of Single)
        Dim flx = CDFlexoEnvolvente(tr)
        Dim cor = CDCortanteTramo(tr)
        If flx > 0 Then valores.Add(flx)
        If cor > 0 Then valores.Add(cor)
        If valores.Count = 0 Then Return 0
        Return valores.Min()
    End Function

    ' =====================================================================
    ' ORIENTACIÓN LOCAL
    ' =====================================================================
    ' Lee los ángulos de orientación desde las dos tablas ETABS que los
    ' publican: "Frame Assigns - Local Axes" para frames (columna "Angle") y
    ' "Pier Section Properties" para piers (columna "AxisAngle"). Ambas
    ' pueden venir vacías o faltar; en ese caso simplemente no se actualiza.
    '
    ' Puebla cColumnas.AngulosPorLabel con clave "Name_Elemento|Piso" y aplica
    ' el ángulo encontrado a cada Tramo_Columna.AnguloOrientacion. Idempotente.
    ' =====================================================================
    Public Shared Function AplicarAngulosOrientacion(proyecto As Proyecto,
                                                     dtFrameLocalAxes As DataTable,
                                                     dtPierSectionProperties As DataTable) As Integer
        If proyecto Is Nothing OrElse proyecto.Elementos Is Nothing Then Return 0
        Dim cols = proyecto.Elementos.Columnas
        If cols Is Nothing OrElse cols.Lista_Columnas Is Nothing Then Return 0
        If cols.AngulosPorLabel Is Nothing Then
            cols.AngulosPorLabel = New Dictionary(Of String, Single)(StringComparer.OrdinalIgnoreCase)
        End If
        Dim mapa = cols.AngulosPorLabel

        ' --- Frame Assigns - Local Axes --------------------------------------
        If dtFrameLocalAxes IsNot Nothing AndAlso dtFrameLocalAxes.Rows.Count >= 3 Then
            Dim colStory = BuscarColumnaDT(dtFrameLocalAxes, "Story")
            Dim colLabel = BuscarColumnaDT(dtFrameLocalAxes, "Label", "UniqueName")
            Dim colAngle = BuscarColumnaDT(dtFrameLocalAxes, "Angle")
            If colLabel >= 0 AndAlso colAngle >= 0 Then
                For r As Integer = 2 To dtFrameLocalAxes.Rows.Count - 1
                    Dim lbl = Convert.ToString(dtFrameLocalAxes.Rows(r)(colLabel)).Trim()
                    Dim sty = If(colStory >= 0, Convert.ToString(dtFrameLocalAxes.Rows(r)(colStory)).Trim(), "")
                    If lbl = "" Then Continue For
                    Dim ang As Single
                    If Not Single.TryParse(Convert.ToString(dtFrameLocalAxes.Rows(r)(colAngle)),
                                           Globalization.NumberStyles.Float,
                                           Globalization.CultureInfo.InvariantCulture, ang) Then Continue For
                    mapa(ClaveAngulo(lbl, sty)) = ang
                    ' Fallback por label-solo: primera coincidencia (si no está ya).
                    ' Cubre el caso en que la hoja no tenga fila para una historia
                    ' específica (p.ej. cubierta) y nuestro tramo no matchee exacto.
                    Dim keyLbl = ClaveAngulo(lbl, "")
                    If Not mapa.ContainsKey(keyLbl) Then mapa(keyLbl) = ang
                Next
            End If
        End If

        ' --- Pier Section Properties: AxisAngle ------------------------------
        If dtPierSectionProperties IsNot Nothing AndAlso dtPierSectionProperties.Rows.Count >= 3 Then
            Dim colStory = BuscarColumnaDT(dtPierSectionProperties, "Story")
            Dim colPier = BuscarColumnaDT(dtPierSectionProperties, "Pier", "SectionName")
            Dim colAxis = BuscarColumnaDT(dtPierSectionProperties, "AxisAngle", "Axis Angle")
            If colPier >= 0 AndAlso colAxis >= 0 Then
                For r As Integer = 2 To dtPierSectionProperties.Rows.Count - 1
                    Dim lbl = Convert.ToString(dtPierSectionProperties.Rows(r)(colPier)).Trim()
                    Dim sty = If(colStory >= 0, Convert.ToString(dtPierSectionProperties.Rows(r)(colStory)).Trim(), "")
                    If lbl = "" Then Continue For
                    Dim ang As Single
                    If Not Single.TryParse(Convert.ToString(dtPierSectionProperties.Rows(r)(colAxis)),
                                           Globalization.NumberStyles.Float,
                                           Globalization.CultureInfo.InvariantCulture, ang) Then Continue For
                    mapa(ClaveAngulo(lbl, sty)) = ang
                    Dim keyLbl = ClaveAngulo(lbl, "")
                    If Not mapa.ContainsKey(keyLbl) Then mapa(keyLbl) = ang
                Next
            End If
        End If

        Return AplicarAngulosDesdeMapa(cols)
    End Function

    ' Aplica los ángulos del mapa a Tramo_Columna.AnguloOrientacion. Útil
    ' cuando el mapa ya está poblado (p. ej. tras deserializar un .esm) y hay
    ' que re-aplicar sin volver a leer el Excel.
    Public Shared Function AplicarAngulosDesdeMapa(cols As cColumnas) As Integer
        If cols Is Nothing OrElse cols.Lista_Columnas Is Nothing Then Return 0
        If cols.AngulosPorLabel Is Nothing OrElse cols.AngulosPorLabel.Count = 0 Then Return 0

        Dim actualizadas As Integer = 0
        For Each col In cols.Lista_Columnas
            If col Is Nothing OrElse col.Lista_Tramos_Columnas Is Nothing Then Continue For
            For Each tr In col.Lista_Tramos_Columnas
                If tr Is Nothing OrElse String.IsNullOrWhiteSpace(tr.Name_Elemento) Then Continue For
                Dim claveConPiso = ClaveAngulo(tr.Name_Elemento, tr.Piso)
                Dim ang As Single
                If cols.AngulosPorLabel.TryGetValue(claveConPiso, ang) Then
                    tr.AnguloOrientacion = ang
                    actualizadas += 1
                    Continue For
                End If
                ' Fallback: sin piso. Un frame con el mismo label suele compartir ángulo
                ' entre pisos; aceptamos cualquier entrada que coincida solo por label.
                Dim claveSinPiso = ClaveAngulo(tr.Name_Elemento, "")
                If cols.AngulosPorLabel.TryGetValue(claveSinPiso, ang) Then
                    tr.AnguloOrientacion = ang
                    actualizadas += 1
                End If
            Next
        Next
        Return actualizadas
    End Function

    Private Shared Function ClaveAngulo(label As String, story As String) As String
        Return $"{(If(label, "")).Trim().ToUpperInvariant()}|{(If(story, "")).Trim().ToUpperInvariant()}"
    End Function

    ' Busca una columna de DataTable por nombre (primero por Columns, después
    ' por el header de la fila 0 — ETABS a veces exporta con nombres genéricos
    ' Column1..N y pone el header en los datos). Devuelve -1 si no encuentra.
    Private Shared Function BuscarColumnaDT(dt As DataTable, ParamArray nombres As String()) As Integer
        If dt Is Nothing OrElse nombres Is Nothing OrElse nombres.Length = 0 Then Return -1
        For Each n In nombres
            Dim nTrim = n.Replace(" ", "").ToUpperInvariant()
            For ci As Integer = 0 To dt.Columns.Count - 1
                Dim hc = dt.Columns(ci).ColumnName.Replace(" ", "").ToUpperInvariant()
                If hc = nTrim Then Return ci
            Next
            If dt.Rows.Count > 0 Then
                For ci As Integer = 0 To dt.Columns.Count - 1
                    Dim raw = Convert.ToString(dt.Rows(0)(ci)).Replace(" ", "").ToUpperInvariant()
                    If raw = nTrim Then Return ci
                Next
            End If
        Next
        Return -1
    End Function

    ''' <summary>
    ''' Agrupa las filas de "Conc Col Sum - ACI 318-14" por (Piso, Label) y produce
    ''' una Tramo_Columna por grupo. Bottom = primera fila del grupo (Station mínima
    ''' del primer sub-frame), Top = última fila del grupo (Station máxima del último
    ''' sub-frame). ETABS lista los sub-frames de abajo hacia arriba y las stations
    ''' crecen dentro de cada sub-frame, así que el orden de aparición equivale a la
    ''' posición física en la columna.
    '''
    ''' Por qué agrupar: ETABS parte una columna física en varios sub-frames cuando
    ''' tiene nodos intermedios (vigas que la atan a mitad de altura). Cada sub-frame
    ''' exporta 3 stations propias y arranca su Station en 0, así que una columna
    ''' partida en dos trae 6 filas con el mismo (Piso, Label) pero dos UniqueName
    ''' distintos. Sin agrupar, el loop original creaba un Tramo_Columna por cada
    ''' Station=0 y además calculaba As_Top con un look-ahead frágil que leía la
    ''' fila de la columna siguiente. Cubierto por ColumnaServiceTests.
    ''' </summary>
    Public Shared Function ParsearDisenoColumnasFrame(Tabla As DataGridView,
                                                      Col_Piso As Integer,
                                                      Col_Label As Integer,
                                                      Col_Seccion As Integer,
                                                      Col_Station As Integer,
                                                      Col_As_Req As Integer) As List(Of Tramo_Columna)
        Dim resultado As New List(Of Tramo_Columna)
        If Tabla Is Nothing OrElse Tabla.Rows.Count <= 2 Then Return resultado

        ' Las filas 0 y 1 son encabezados/unidades; los datos empiezan en 2.
        Dim ordenGrupos As New List(Of String)
        Dim grupos As New Dictionary(Of String, List(Of Integer))
        For i = 2 To Tabla.Rows.Count - 1
            Dim piso As String = LeerCeldaTexto(Tabla, i, Col_Piso)
            Dim label As String = LeerCeldaTexto(Tabla, i, Col_Label)
            If piso = "" OrElse label = "" Then Continue For
            Dim key As String = piso & "||" & label
            If Not grupos.ContainsKey(key) Then
                grupos(key) = New List(Of Integer)
                ordenGrupos.Add(key)
            End If
            grupos(key).Add(i)
        Next

        For Each key In ordenGrupos
            Dim idxs = grupos(key)
            Dim iBot As Integer = idxs(0)
            Dim iTop As Integer = idxs(idxs.Count - 1)

            Dim tramo As New Tramo_Columna
            tramo.Piso = LeerCeldaTexto(Tabla, iBot, Col_Piso)
            tramo.Name_Elemento = LeerCeldaTexto(Tabla, iBot, Col_Label)
            tramo.Seccion = LeerCeldaTexto(Tabla, iBot, Col_Seccion)

            ' E23: As viene en m², convertir a mm².
            tramo.As_Req_Bottom = LeerCeldaSingle(Tabla, iBot, Col_As_Req) * 1000000
            tramo.As_Req_Top = LeerCeldaSingle(Tabla, iTop, Col_As_Req) * 1000000

            resultado.Add(tramo)
        Next
        Return resultado
    End Function

    Private Shared Function LeerCeldaTexto(Tabla As DataGridView, fila As Integer, col As Integer) As String
        If col < 0 OrElse col >= Tabla.Columns.Count Then Return ""
        Dim v = Tabla.Rows(fila).Cells(col).Value
        If v Is Nothing OrElse v Is DBNull.Value Then Return ""
        Return v.ToString().Trim()
    End Function

    Private Shared Function LeerCeldaSingle(Tabla As DataGridView, fila As Integer, col As Integer) As Single
        If col < 0 OrElse col >= Tabla.Columns.Count Then Return 0
        Dim v = Tabla.Rows(fila).Cells(col).Value
        If v Is Nothing OrElse v Is DBNull.Value Then Return 0
        Dim d As Single
        If Single.TryParse(Convert.ToString(v), Globalization.NumberStyles.Float,
                           Globalization.CultureInfo.InvariantCulture, d) Then Return d
        Return 0
    End Function

    ' =========================================================================
    '  Derivados del refuerzo (compartidos entre Button1_Click UI y el importador)
    ' =========================================================================

    ''' <summary>
    ''' Toma un <see cref="Tramo_Columna"/> con <c>Refuerzo_Col_Top/Bottom.Barras_*</c>,
    ''' geometría (<c>B_Plano/H_Plano/Diametro/EsCircular/fc</c>) y campos de estribos
    ''' (<c>Num_Ramas_*/Numero_Barras_Estribo/Separacion_*</c>) ya asignados, y calcula
    ''' los derivados que el flujo posterior (DI, cortante, confinamiento) necesita:
    ''' As_Col_*, Cuantia_*, Cantidad_Barras_*, Lista_Detalles_Refuerzo_* (coordenadas
    ''' de cada barra), As_Sent_*, Ash_Col_*, Barra_Long_Min. Limpia
    ''' <c>Distribucion_Personalizada</c> y <c>Lista_Barras_Seccion</c> para que la
    ''' siguiente ejecución del DI tome el arreglo recién distribuido.
    '''
    ''' Lógica extraída de <c>Form_02_00_PagInfoColumnas.Button1_Click</c> (bloque
    ''' que corre tras volcar la grilla al modelo) para que el importador de refuerzo
    ''' y el flujo manual produzcan exactamente los mismos derivados.
    ''' </summary>
    Public Shared Sub CalcularDerivadosRefuerzo(tramo As Tramo_Columna)
        If tramo Is Nothing OrElse tramo.Refuerzo_Col_Top Is Nothing OrElse tramo.Refuerzo_Col_Bottom Is Nothing Then Return
        Dim rtop = tramo.Refuerzo_Col_Top
        Dim rbot = tramo.Refuerzo_Col_Bottom

        tramo.As_Col_Top =
            AreaRefuerzo("#2") * rtop.Barras_2 + AreaRefuerzo("#3") * rtop.Barras_3 +
            AreaRefuerzo("#4") * rtop.Barras_4 + AreaRefuerzo("#5") * rtop.Barras_5 +
            AreaRefuerzo("#6") * rtop.Barras_6 + AreaRefuerzo("#7") * rtop.Barras_7 +
            AreaRefuerzo("#8") * rtop.Barras_8 + AreaRefuerzo("#10") * rtop.Barras_10

        tramo.As_Col_Bottom =
            AreaRefuerzo("#2") * rbot.Barras_2 + AreaRefuerzo("#3") * rbot.Barras_3 +
            AreaRefuerzo("#4") * rbot.Barras_4 + AreaRefuerzo("#5") * rbot.Barras_5 +
            AreaRefuerzo("#6") * rbot.Barras_6 + AreaRefuerzo("#7") * rbot.Barras_7 +
            AreaRefuerzo("#8") * rbot.Barras_8 + AreaRefuerzo("#10") * rbot.Barras_10

        tramo.Cantidad_Barras_Top = rtop.Barras_2 + rtop.Barras_3 + rtop.Barras_4 + rtop.Barras_5 +
                                     rtop.Barras_6 + rtop.Barras_7 + rtop.Barras_8 + rtop.Barras_10
        tramo.Cantidad_Barras_Bottom = rbot.Barras_2 + rbot.Barras_3 + rbot.Barras_4 + rbot.Barras_5 +
                                        rbot.Barras_6 + rbot.Barras_7 + rbot.Barras_8 + rbot.Barras_10

        Dim Ag_sec As Single = If(tramo.EsCircular,
                                  CSng(Math.PI * tramo.Diametro ^ 2 / 4),
                                  tramo.B_Plano * tramo.H_Plano)
        tramo.Cuantia_Col_Top = If(Ag_sec > 0, tramo.As_Col_Top / (Ag_sec * 1000000), 0)
        tramo.Cuantia_Col_Bottom = If(Ag_sec > 0, tramo.As_Col_Bottom / (Ag_sec * 1000000), 0)

        Dim As_Eq_Top As Single = If(tramo.Cantidad_Barras_Top > 0, tramo.As_Col_Top / tramo.Cantidad_Barras_Top, 0)
        Dim As_Eq_Bot As Single = If(tramo.Cantidad_Barras_Bottom > 0, tramo.As_Col_Bottom / tramo.Cantidad_Barras_Bottom, 0)

        tramo.Lista_Detalles_Refuerzo_Top.Clear()
        tramo.Lista_Detalles_Refuerzo_Bottom.Clear()

        If tramo.EsCircular Then
            tramo.TipoTransversal = "Espiral"
            PoblarBarrasTramo(tramo.Lista_Detalles_Refuerzo_Top,
                               DistribuirBarrasEnCirculo(tramo.Diametro, 0.05F, tramo.Cantidad_Barras_Top),
                               As_Eq_Top, tramo.Cantidad_Barras_Top)
            PoblarBarrasTramo(tramo.Lista_Detalles_Refuerzo_Bottom,
                               DistribuirBarrasEnCirculo(tramo.Diametro, 0.05F, tramo.Cantidad_Barras_Bottom),
                               As_Eq_Bot, tramo.Cantidad_Barras_Bottom)
        Else
            PoblarBarrasTramo(tramo.Lista_Detalles_Refuerzo_Top,
                               DistribuirBarrasConEsquinas(tramo.B_Plano, tramo.H_Plano, tramo.Cantidad_Barras_Top),
                               As_Eq_Top, tramo.Cantidad_Barras_Top)
            PoblarBarrasTramo(tramo.Lista_Detalles_Refuerzo_Bottom,
                               DistribuirBarrasConEsquinas(tramo.B_Plano, tramo.H_Plano, tramo.Cantidad_Barras_Bottom),
                               As_Eq_Bot, tramo.Cantidad_Barras_Bottom)
        End If

        ' Al volver a derivar, descartamos cualquier distribución personalizada previa:
        ' la grilla y la coord de cada barra se regeneran desde cero.
        tramo.Distribucion_Personalizada = False
        tramo.Lista_Barras_Seccion.Clear()

        tramo.Barra_Long_Min = BarraMinLongDe(rtop)

        ' Área del estribo y Ash colocado. Dos modos:
        '  - Numero_Barras_Estribo = "#N" (JSON del importador o la grilla cuando el usuario
        '    elige una designación estándar): el área viene de AreaRefuerzo("#N") y se usa
        '    la misma para Largo y Corto.
        '  - Numero_Barras_Estribo = "User" (solo flujo manual): el caller UI ya escribió
        '    tramo.As_Sent_Largo/Corto desde la grilla antes de invocarnos; no los pisamos.
        If Not String.IsNullOrEmpty(tramo.Numero_Barras_Estribo) AndAlso
           Not String.Equals(tramo.Numero_Barras_Estribo, "User", StringComparison.OrdinalIgnoreCase) Then
            Dim areaEst As Single = 0
            Try
                areaEst = AreaRefuerzo(tramo.Numero_Barras_Estribo)
            Catch
                areaEst = 0
            End Try
            tramo.As_Sent_Largo = areaEst
            tramo.As_Sent_Corto = areaEst
        End If
        tramo.Ash_Col_Largo = tramo.Num_Ramas_Largo * tramo.As_Sent_Largo
        tramo.Ash_Col_Corto = tramo.Num_Ramas_Corto * tramo.As_Sent_Corto
    End Sub

    Private Shared Sub PoblarBarrasTramo(lista As List(Of Tramo_Columna.Detalles_Refuerzo_Longitudinal),
                                          coords As Single(,), asEq As Single, n As Integer)
        For j = 0 To n - 1
            lista.Add(New Tramo_Columna.Detalles_Refuerzo_Longitudinal() With {
                .Name_Barra = j + 1, .Asb = asEq,
                .Db = Math.Sqrt(4 * asEq / Math.PI),
                .Coordenada_X = coords(j, 1), .Coordenada_Y = coords(j, 2)})
        Next
    End Sub

    ''' <summary>Barra longitudinal más pequeña presente en el Top (el flujo original
    ''' solo mira Top). Default "#10" si no hay ninguna.</summary>
    Private Shared Function BarraMinLongDe(r As Tramo_Columna.Refuerzo_Longitudinal) As String
        If r.Barras_2 > 0 Then Return "#2"
        If r.Barras_3 > 0 Then Return "#3"
        If r.Barras_4 > 0 Then Return "#4"
        If r.Barras_5 > 0 Then Return "#5"
        If r.Barras_6 > 0 Then Return "#6"
        If r.Barras_7 > 0 Then Return "#7"
        If r.Barras_8 > 0 Then Return "#8"
        Return "#10"
    End Function

    ' =========================================================================
    '  Cálculo completo por columna (compartido entre Button2_Click UI y el importador)
    ' =========================================================================

    ''' <summary>
    ''' Para una columna con refuerzo ya calculado (ver <see cref="CalcularDerivadosRefuerzo"/>),
    ''' corre las verificaciones NSR-10 completas por tramo: F_Flexo, Cortante (circular /
    ''' rectangular), Confinamiento, DI biaxial (F_Interaccion, Combo_Gobernante_DI, curvas
    ''' Lista_DI_*), L0 provisto y chequeo, envolvente en <c>col.Lista_F</c> / <c>Lista_F_Piso</c>,
    ''' y recarga <c>col.Lista_ALR</c> desde <c>Lista_Combinaciones_ALR</c>.
    '''
    ''' Extracción del cuerpo del <c>For Each col</c> de <see cref="Form_02_00_PagInfoColumnas"/>
    ''' Button2_Click (líneas 448-571) **sin** repoblar los ComboBox de otros forms, que eso es
    ''' responsabilidad de la UI. Disipación hardcoded "DMO" igual que el flujo original.
    ''' </summary>
    Public Shared Sub RecalcularColumnaCompleta(col As Columna, proyecto As Proyecto)
        If col Is Nothing OrElse col.Lista_Tramos_Columnas Is Nothing Then Return

        col.Lista_F.Clear()
        col.Lista_F_Piso.Clear()

        Dim envVal As Single() = {100, 100, 100}     ' Flexo envolvente, F_Cortante_2, F_Cortante_3 (todos "menor es peor")
        Dim envPiso As String() = {"", "", ""}
        Dim transCirc As String = If(proyecto?.Elementos?.Columnas?.Trans_Circular, "Espiral")
        Dim combosD As IEnumerable(Of String) = Nothing
        Dim combosDList = proyecto?.Elementos?.Columnas?.ListA_Combinaciones_Design
        If combosDList IsNot Nothing AndAlso combosDList.Count > 0 Then combosD = combosDList

        For Each sec In col.Lista_Tramos_Columnas
            ' ── Flexo-compresión (cuantía colocada vs requerida) ─────────
            sec.F_Flexo_Top = If(sec.As_Req_Top > 0, CSng(Math.Round(sec.As_Col_Top / sec.As_Req_Top, 2)), 0)
            sec.F_Flexo_Bottom = If(sec.As_Req_Bottom > 0, CSng(Math.Round(sec.As_Col_Bottom / sec.As_Req_Bottom, 2)), 0)

            ' ── Cortante ─────────────────────────────────────────────────
            If sec.EsCircular Then
                Dim r = FuncionCortanteCircular(sec.Diametro, sec.fc, 420, sec.Separacion_Estribos, sec.Numero_Barras_Estribo,
                                                 Math.Abs(sec.V2), Math.Abs(sec.V3), Math.Abs(sec.Pu_V2), sec.As_Sent_Largo)
                sec.Vc_2 = r(1) : sec.Vs_2 = r(2) : sec.Vn_2 = r(3) : sec.Vu_2 = r(4) : sec.F_Cortante_2 = r(5)
                sec.Vc_3 = r(1) : sec.Vs_3 = r(2) : sec.Vn_3 = r(3) : sec.Vu_3 = r(4) : sec.F_Cortante_3 = r(5)
            Else
                Dim rL = FuncionCortante(sec.B_Plano, sec.H_Plano, sec.fc, 420, sec.Separacion_Estribos,
                                          sec.Numero_Barras_Estribo, sec.Num_Ramas_Largo,
                                          Math.Abs(sec.V2), Math.Abs(sec.Pu_V2), sec.As_Sent_Largo)
                Dim rC = FuncionCortante(sec.H_Plano, sec.B_Plano, sec.fc, 420, sec.Separacion_Estribos,
                                          sec.Numero_Barras_Estribo, sec.Num_Ramas_Corto,
                                          Math.Abs(sec.V3), Math.Abs(sec.Pu_V3), sec.As_Sent_Corto)
                sec.Vc_2 = rL(1) : sec.Vs_2 = rL(2) : sec.Vn_2 = rL(3) : sec.Vu_2 = rL(4) : sec.F_Cortante_2 = rL(5)
                sec.Vc_3 = rC(1) : sec.Vs_3 = rC(2) : sec.Vn_3 = rC(3) : sec.Vu_3 = rC(4) : sec.F_Cortante_3 = rC(5)
            End If

            ' ── Confinamiento ────────────────────────────────────────────
            If sec.EsCircular Then
                Dim rConf = FuncionConfinamientoCircular(sec.Diametro, sec.fc, 420, sec.Separacion_Estribos,
                                                          sec.Barra_Long_Min, sec.Numero_Barras_Estribo, "DMO", transCirc)
                sec.Ash_L = rConf(1) : sec.Ramas_Req_L = rConf(2) : sec.S0_L = rConf(3) : sec.L0_L = rConf(4)
                sec.Ash_C = rConf(1) : sec.Ramas_Req_C = rConf(2) : sec.S0_C = rConf(3) : sec.L0_C = rConf(4)
                Dim aspReal As Single = sec.Ash_Col_Largo + sec.Ash_Col_Corto
                sec.F_Ash_Largo = CSng(Math.Round(If(sec.Ash_L > 0, aspReal / sec.Ash_L, 100), 2))
                sec.F_Ash_Corto = sec.F_Ash_Largo
            Else
                Dim rL = FuncionConfinamiento(sec.B_Plano, sec.H_Plano, sec.fc, 420, sec.Separacion_Estribos,
                                               sec.Barra_Long_Min, sec.Numero_Barras_Estribo, "DMO")
                Dim rC = FuncionConfinamiento(sec.H_Plano, sec.B_Plano, sec.fc, 420, sec.Separacion_Estribos,
                                               sec.Barra_Long_Min, sec.Numero_Barras_Estribo, "DMO")
                sec.Ash_L = rL(1) : sec.Ramas_Req_L = rL(2) : sec.S0_L = rL(3) : sec.L0_L = rL(4)
                sec.Ash_C = rC(1) : sec.Ramas_Req_C = rC(2) : sec.S0_C = rC(3) : sec.L0_C = rC(4)
                sec.F_Ash_Largo = If(sec.Ash_L > 0, CSng(Math.Round(sec.Ash_Col_Largo / sec.Ash_L, 2)), 0)
                sec.F_Ash_Corto = If(sec.Ash_C > 0, CSng(Math.Round(sec.Ash_Col_Corto / sec.Ash_C, 2)), 0)
            End If

            ' ── DI biaxial (Bresler). Si no hay combinaciones de diseño, se omite
            '    — el ingeniero las selecciona después y re-ejecuta Button2 (Calcular).
            If combosD IsNot Nothing Then
                If sec.EsCircular Then
                    Dim okTop = FuncionDiagramaColumnaCircular(sec, 420.0F, 200000.0F, "Top", combosD)
                    Dim dcTop As Single = If(okTop, sec.F_Interaccion, 0)
                    FuncionDiagramaColumnaCircular(sec, 420.0F, 200000.0F, "Bottom", combosD)
                    If dcTop > sec.F_Interaccion Then sec.F_Interaccion = dcTop
                ElseIf sec.Distribucion_Personalizada Then
                    FuncionDiagramaColumna(sec, 420.0F, 200000.0F, "Top", combosD)
                Else
                    Dim okTop = FuncionDiagramaColumna(sec, 420.0F, 200000.0F, "Top", combosD)
                    Dim dcTop As Single = If(okTop, sec.F_Interaccion, 0)
                    FuncionDiagramaColumna(sec, 420.0F, 200000.0F, "Bottom", combosD)
                    If dcTop > sec.F_Interaccion Then sec.F_Interaccion = dcTop
                End If
            End If

            ' ── L0 provisto vs requerido ─────────────────────────────────
            sec.L0_Prov = CSng(Math.Round(0.05 + sec.Num_Estribos_ZC * sec.Separacion_Estribos + 0.05, 3))
            Dim l0Req As Single = Math.Max(sec.L0_L, sec.L0_C)
            If l0Req > 0 Then sec.F_L0 = CSng(Math.Round(sec.L0_Prov / l0Req, 2))

            ' ── Envolvente por columna (menor valor del tramo) ───────────
            Dim envolTramo As Single = CDFlexoEnvolvente(sec)
            If envolTramo > 0 AndAlso envVal(0) > envolTramo Then envVal(0) = envolTramo : envPiso(0) = sec.Piso
            If envVal(1) > sec.F_Cortante_2 Then envVal(1) = sec.F_Cortante_2 : envPiso(1) = sec.Piso
            If envVal(2) > sec.F_Cortante_3 Then envVal(2) = sec.F_Cortante_3 : envPiso(2) = sec.Piso
        Next

        col.Lista_F.AddRange(envVal)
        col.Lista_F_Piso.AddRange(envPiso)

        ' ── ALR por combinación en el último tramo ───────────────────────
        col.Lista_ALR.Clear()
        Dim combosALR = proyecto?.Elementos?.Columnas?.Lista_Combinaciones_ALR
        If combosALR IsNot Nothing AndAlso col.Lista_Tramos_Columnas.Count > 0 Then
            Dim ultimo = col.Lista_Tramos_Columnas(col.Lista_Tramos_Columnas.Count - 1)
            For Each nombre In combosALR
                Dim combMatch = ultimo.Lista_Combinaciones?.Find(Function(p) p.Name = nombre)
                If combMatch Is Nothing Then Continue For
                Dim Ag_alr As Single = If(ultimo.EsCircular,
                                           CSng(Math.PI * ultimo.Diametro ^ 2 / 4),
                                           ultimo.B_Plano * ultimo.H_Plano)
                col.Lista_ALR.Add(New Columna.ALR With {
                    .Combinacion = nombre,
                    .ALR = CSng(Math.Round(Math.Abs(combMatch.P) / (ultimo.fc * Ag_alr * 1000), 2))})
            Next
        End If
    End Sub

End Class
