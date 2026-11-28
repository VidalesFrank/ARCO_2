Imports ARCO.Funciones_00_Varias

' Servicio de negocio del módulo Pilas — cálculos NSR-10 puros y construcción de secciones.
' Renombrado desde Funciones_01_Pilas (agosto 2026) para alinear la arquitectura con
' VigaService / NervioService (patrón: co-ubicado con su formulario en Formularios/XX_XXX/).
Public Class PilaService

    Public Shared Proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto


    ' =========================================================================
    ' Construye los Elemento_Pila a partir de los parámetros comunes del UI y
    ' la lista de labels de apoyos. Reemplaza el loop inline de Button1_Click
    ' del formulario — separa lógica de dominio de la manipulación del DataGridView.
    '
    ' Si cPilas.CoordsPorLabel tiene una entrada para el nombre del elemento, se
    ' escribe CoordX/CoordY/TieneCoordenadas directamente sobre el Elemento_Pila
    ' creado. Así la planta no depende de que CoordsPorLabel sobreviva al .esm.
    ' =========================================================================
    Public Shared Sub CrearSeccionesDesdeParametros(pilas As cPilas,
                                                    params As ParametrosSeccionPila,
                                                    nombresElementos As List(Of String))
        Dim coordsMap As Dictionary(Of String, System.Drawing.PointF) = pilas.CoordsPorLabel
        pilas.ListaElementos.Clear()
        For Each nombreElemento In nombresElementos
            Dim seccion As New Elemento_Pila With {
                .Name_Elemento    = nombreElemento,
                .Name_Label       = nombreElemento,
                .Df               = params.Df,
                .Dc               = params.Dc,
                .L_Pila           = params.L_Pila,
                .fc               = params.Fc,
                .Opcion_Hueca     = If(params.EsHueca, "Si", "No"),
                .Esp_Anillo       = If(params.EsHueca, params.EspAnillo, 0),
                .N_Barra_Long     = params.NBarraLong,
                .Cant_Barras_Long = params.CantBarrasLong,
                .N_Barra_Trans    = params.NBarraTrans,
                .Separacion_Trans = params.SeparacionTrans,
                .Acero_Long       = CDbl(AreaRefuerzo(params.NBarraLong))
            }
            If coordsMap IsNot Nothing Then
                Dim pt As System.Drawing.PointF
                If coordsMap.TryGetValue(nombreElemento, pt) Then
                    seccion.CoordX = pt.X
                    seccion.CoordY = pt.Y
                    seccion.TieneCoordenadas = True
                End If
            End If
            pilas.ListaElementos.Add(seccion)
        Next
    End Sub


    ' =========================================================================
    ' CHEQUEOS DE ESFUERZOS (columnas "Chequeo 1" a "Chequeo 5" de TablaRevi)
    '
    ' CONVENIO DE SIGNOS DEL MÓDULO: FZ de Joint Reactions es POSITIVO en
    ' COMPRESIÓN. No es casualidad: al leer "Pier Forces" se invierte el P de
    ' ETABS justamente para que coincida con Joint Reactions
    ' (Funciones_00_Varias: "P negativo = compresión -> FZ positivo = compresión").
    ' Por eso:
    '   - Chequeos 1..4 (compresión) toman Max(FZ) -> la compresión máxima, > 0.
    '   - Chequeo 5    (tracción)    toma  Min(FZ) -> el valor más NEGATIVO, que
    '     es la tracción. Solo hay tracción si ese mínimo es negativo.
    '
    ' SENTINELA COMPARTIDA: C/D = 0 significa "no aplica / sin cálculo". Así ya
    ' lo leen Form_Graficos_Pilas (tooltip de tracción solo si > 0) y
    ' ReporteRevisionService.MinEsfConcreto (Where v > 0). Estas funciones nunca
    ' devuelven infinito ni negativo: eran los dos valores que pintaban de rojo
    ' un chequeo inexistente y rompían la exportación a Excel.
    ' =========================================================================

    ''' <summary>
    ''' C/D a compresión: (coef x fc x Ag) / P. El coeficiente es el límite de
    ''' esfuerzo en el concreto (0.25 Ps est., 0.33 Ps din., 0.35 Pu).
    ''' </summary>
    ''' <param name="agF">Área del fuste [m2].</param>
    ''' <param name="p">Compresión máxima [kN], positiva. Si es menor o igual a
    ''' cero no hay demanda de compresión en las combinaciones elegidas y se
    ''' devuelve 0 (no aplica), no infinito.</param>
    Public Shared Function ChequeoCompresion(coef As Double, fc As Double,
                                             agF As Double, p As Double) As Single
        If p <= 0 Then Return 0
        If coef <= 0 OrElse fc <= 0 OrElse agF <= 0 Then Return 0
        ' fc [MPa] x Ag [m2] x 1000 = kN
        Return CSng(coef * fc * agF * 1000.0 / p)
    End Function

    ''' <summary>
    ''' C/D a tracción: phi x fy x As_total / |Pu_tracción|, con phi = 0.90
    ''' (NSR-10 C.9.3.2.2, tracción axial). Todo el tirón lo toma el acero: el
    ''' concreto fisurado no aporta.
    ''' </summary>
    ''' <param name="pTraccion">Mínimo de FZ [kN] con el signo de ETABS. Solo
    ''' aplica si es NEGATIVO; si es mayor o igual a cero la pila nunca se
    ''' levanta y el chequeo no aplica (0).</param>
    ''' <param name="areaBarra">Área de UNA barra longitudinal [mm2].</param>
    Public Shared Function ChequeoTraccion(pTraccion As Double, fy As Double,
                                           areaBarra As Double, cantBarras As Double) As Single
        If pTraccion >= 0 Then Return 0
        If fy <= 0 OrElse areaBarra <= 0 OrElse cantBarras <= 0 Then Return 0
        Dim phiTn As Double = 0.9 * fy * areaBarra * cantBarras   ' MPa x mm2 = N
        Return CSng(phiTn / (Math.Abs(pTraccion) * 1000.0))       ' N / (kN -> N)
    End Function

    ''' <summary>
    ''' Mínimo C/D entre los cinco chequeos de esfuerzos que apliquen; 0 si no
    ''' aplica ninguno. Criterio único para el veredicto "Cargas" del resumen,
    ''' el dashboard y el reporte de revisión.
    ''' </summary>
    Public Shared Function MinChequeoEsfuerzos(p As Elemento_Pila) As Double
        If p Is Nothing Then Return 0
        Dim valores = {p.Check1_PsE, p.Check2_PsD, p.Check3_PuE, p.Check4_PuD, p.Check5_PuT}.
                      Where(Function(v) v > 0 AndAlso Not Single.IsInfinity(v)).ToList()
        If valores.Count = 0 Then Return 0
        ' Redondeado a los dos decimales que se muestran: el veredicto tiene que
        ' coincidir con la tabla. Un C/D que se imprime 0.90 vale 0.8999999 como
        ' Single, y comparado crudo contra el umbral salía "no cumple".
        Return Math.Round(CDbl(valores.Min()), 2)
    End Function

    ''' <summary>
    ''' True si todos los chequeos de esfuerzos que aplican alcanzan el umbral
    ''' único del programa. Sin ningún chequeo calculado devuelve False
    ''' ("Revisar"): no se puede afirmar que cumple algo que no se calculó.
    ''' </summary>
    Public Shared Function CumpleEsfuerzos(p As Elemento_Pila) As Boolean
        Dim minimo As Double = MinChequeoEsfuerzos(p)
        Return minimo > 0 AndAlso minimo >= Funciones_00_Varias.UMBRAL_CD
    End Function

    ''' <summary>
    ''' Peor C/D del chequeo "esfuerzos transmitidos al suelo": Q_total / Ps
    ''' en los casos estático y dinámico. Sentinela 0 = ninguno aplica.
    ''' </summary>
    Public Shared Function PeorCDSuelo(p As Elemento_Pila) As Double
        If p Is Nothing Then Return 0
        Dim vals = {CSng(p.Relacion_EsfE), CSng(p.Relacion_EsfD)}.
                   Where(Function(v) v > 0 AndAlso Not Single.IsInfinity(v)).ToList()
        If vals.Count = 0 Then Return 0
        Return Math.Round(CDbl(vals.Min()), 2)
    End Function

    ''' <summary>
    ''' Peor C/D del chequeo de cortante: phi Vn / Vu. Un solo valor por pila.
    ''' Sentinela 0 = no calculado.
    ''' </summary>
    Public Shared Function PeorCDCortante(p As Elemento_Pila) As Double
        If p Is Nothing Then Return 0
        If p.FactorShear <= 0 OrElse Single.IsInfinity(p.FactorShear) Then Return 0
        Return Math.Round(CDbl(p.FactorShear), 2)
    End Function

    ''' <summary>
    ''' Peor C/D del chequeo de flexo-compresión: mínimo entre el factor
    ''' diagonal (Mn-Pn gobernante en 2D) y el factor de cortes horizontales
    ''' (M3-P y M2-P). Usa los *_Efectivo que ya incorporan el override manual.
    ''' Sentinela 0 = no calculado.
    ''' </summary>
    Public Shared Function PeorCDFlexo(p As Elemento_Pila) As Double
        If p Is Nothing Then Return 0
        Dim vals = {p.F_Diagonal_Efectivo, p.F_CortesH_Efectivo}.
                   Where(Function(v) v > 0 AndAlso Not Single.IsInfinity(v)).ToList()
        If vals.Count = 0 Then Return 0
        Return Math.Round(CDbl(vals.Min()), 2)
    End Function

    ''' <summary>
    ''' Peor C/D entre TODOS los chequeos que aplican a una pila (esfuerzos
    ''' concreto, esfuerzos al suelo, cortante, flexo-compresión). Si ningún
    ''' chequeo aplica, 0. Es el criterio "global" para la planta: muestra
    ''' siempre el chequeo más crítico.
    ''' </summary>
    Public Shared Function PeorCDGlobal(p As Elemento_Pila) As Double
        If p Is Nothing Then Return 0
        Dim vals = {MinChequeoEsfuerzos(p), PeorCDSuelo(p), PeorCDCortante(p), PeorCDFlexo(p)}.
                   Where(Function(v) v > 0).ToList()
        If vals.Count = 0 Then Return 0
        Return Math.Round(vals.Min(), 2)
    End Function


    '-------------------------- DIAGRAMA DE INTERACCIÓN DE UNA SECCIÓN CIRCULAR --------------------------
    ''' <summary>
    ''' Diagrama P-M de una sección circular maciza. Delega en <c>DI_Circular10</c>
    ''' (el motor del módulo 10: 60 puntos, meseta horizontal en Pn,max, φ único)
    ''' y devuelve el formato de matriz de siempre:
    '''   (k,1) Pn · (k,2) Mn · (k,3) φPn · (k,4) φMn [kN, kN·m], k = 1..n; (1,5) = n.
    ''' R = recubrimiento al centroide de las barras [m]. <paramref name="espiral"/>
    ''' sale de <c>cPilas.Transversal_Circular</c> (Opciones → Condiciones del proyecto).
    ''' Hasta 2026-11-28 había aquí un motor propio de ~10 puntos que arrancaba en
    ''' (0, P₀) y unía el tope con una diagonal, siempre con φ = 0.65 y 0.80·P₀.
    ''' AreaBarraL y ecu se conservan en la firma por compatibilidad: el área sale
    ''' de AreaRefuerzo(Barra) y εcu = 0.003 (C.10.2.3), como antes.
    ''' </summary>
    Public Shared Function DiagramaInteraccionCircular(ByVal D As Single, ByVal R As Single, ByVal Barra As String, ByVal AreaBarraL As Single,
                                                       ByVal NBarras As Single, ByVal Fc As Single, ByVal Es As Single, ByVal ecu As Single,
                                                       ByVal Fy As Single, Optional ByVal espiral As Boolean = False) As Single(,)
        Dim barras = BarrasCirculares(D, R, Barra, CInt(NBarras))
        Dim di = DI_Circular10(D, barras, Fc, Fy, Es, 0.0F, espiral)
        Dim n As Integer = di.Pn.Count
        Dim Resultados(Math.Max(n, 1) + 1, 5) As Single
        For k = 1 To n
            Resultados(k, 1) = di.Pn(k - 1)
            Resultados(k, 2) = di.Mn(k - 1)
            Resultados(k, 3) = di.PhiPn(k - 1)
            Resultados(k, 4) = di.PhiMn(k - 1)
        Next
        Resultados(1, 5) = n
        Return Resultados
    End Function

    ''' <summary>
    ''' N barras iguales repartidas en un círculo de radio D/2 − R, centro en el
    ''' origen (convención de DI_Circular10). Lista vacía si no hay barras.
    ''' </summary>
    Public Shared Function BarrasCirculares(D As Single, R As Single, Barra As String, N As Integer) As List(Of RefuerzoSimple)
        Dim l As New List(Of RefuerzoSimple)
        If N <= 0 OrElse D <= 0 OrElse String.IsNullOrWhiteSpace(Barra) Then Return l
        Dim rb As Single = D / 2 - R
        Dim asb As Single = AreaRefuerzo(Barra)
        Dim db As Single = DiametroRefuerzo(Barra)
        For i = 0 To N - 1
            Dim a = 2 * Math.PI * i / N
            l.Add(New RefuerzoSimple(1, Barra, db, asb, CSng(rb * Math.Cos(a)), CSng(rb * Math.Sin(a))))
        Next
        Return l
    End Function

    ''' <summary>
    ''' Diagrama de interacción de la pila + factores de flexo-compresión
    ''' (recta diagonal y corte horizontal) con todas sus combinaciones.
    ''' Única ruta: la usan "Calcular" (Información Pilas) y el cambio de
    ''' Condiciones del proyecto (espiral / estribos cerrados).
    ''' Devuelve False si la pila no tiene refuerzo longitudinal (factores en 0).
    ''' </summary>
    Public Shared Function CalcularDIyFlexo(p As Elemento_Pila, pilas As cPilas, Optional FT As Double = 1) As Boolean
        Dim fy As Single = If(pilas.Fy > 0, pilas.Fy, 420)
        Dim es As Single = If(pilas.ModuloE_Acero > 0, pilas.ModuloE_Acero, 200000)
        Dim ecu As Single = If(pilas.Def_Uni_ConcAs > 0, pilas.Def_Uni_ConcAs, 0.003F)
        Dim di = DiagramaInteraccionCircular(p.Df, 0.075, p.N_Barra_Long, p.Acero_Long, p.Cant_Barras_Long, p.fc,
                                             es, ecu, fy, pilas.EsEspiral)
        p.Matriz_DI_Mn = New List(Of Single)
        p.Matriz_DI_Pn = New List(Of Single)
        p.Matriz_DI_PhiMn = New List(Of Single)
        p.Matriz_DI_PhiPn = New List(Of Single)
        For j = 1 To CInt(di(1, 5))
            p.Matriz_DI_Mn.Add(di(j, 2))
            p.Matriz_DI_Pn.Add(di(j, 1))
            p.Matriz_DI_PhiMn.Add(di(j, 4))
            p.Matriz_DI_PhiPn.Add(di(j, 3))
        Next

        If p.Matriz_DI_PhiPn.Count = 0 Then
            p.Factor_Diagonal = 0
            p.Factor_CortesH = 0
            Return False
        End If

        Dim FF As Double = 100
        Dim F_Co As Double = 100
        For fi = 0 To p.Matriz_PU.Count - 1
            Dim Pmax As Single = CSng(FT * p.Matriz_PU(fi))
            Dim Mmax As Single = p.Matriz_MU(fi)
            Dim RevServ = FDiagonal(Pmax, Mmax, p.Matriz_DI_PhiPn, p.Matriz_DI_PhiMn)
            If Math.Abs(FF) > Math.Abs(RevServ) Then
                p.Combinacion_Factor_Diagonal = p.Matriz_Combinaciones(fi)
                FF = RevServ
            End If
            If Math.Abs(Pmax) <= p.Matriz_DI_PhiPn(0) Then
                Dim RevCor = FCorte(Pmax, Mmax, p.Matriz_DI_PhiPn, p.Matriz_DI_PhiMn)
                If Math.Abs(F_Co) > Math.Abs(RevCor) Then
                    p.combinacion_Factor_CortesH = p.Matriz_Combinaciones(fi)
                    F_Co = RevCor
                End If
            Else
                F_Co = 0
            End If
        Next
        p.Factor_Diagonal = CSng(FF)
        p.Factor_CortesH = CSng(F_Co)
        Return True
    End Function

    '-------------------------- REVISIÓN A CORTANTE --------------------------
    Public Shared Function ShearCheck(ByVal D As Single, ByVal fc As Single, ByVal Fy As Single, ByVal s As Single, ByVal Ref_Trans As String, ByVal Lista_V2 As List(Of Single),
                                      ByVal Lista_V3 As List(Of Single), ByVal Lista_Pu As List(Of Single), ByVal Opcion_Elemento As String, ByVal Esp_Anillo As Single)
        Dim Vc As Single
        Dim Vc1 As Single
        Dim Vc2 As Single
        Dim Vuu As Single
        Dim Vu As Single
        Dim Vnmax As Single
        Dim Nu As Single
        Dim Revision(1, 7)
        Dim Fmax As Single = 100
        Dim DbT As Single = DiametroRefuerzo(Ref_Trans)
        Dim Ass As Single = AreaRefuerzo(Ref_Trans)
        Dim FT As Single = -1

        If Proyecto.Elementos.Pilas.Opcion_Elemento = "Punto" Then
            FT = 1
        End If

        Dim Ag As Single = Math.PI * D ^ 2 / 4
        Dim D2 As Single
        Dim RelA_E As Single

        If Opcion_Elemento = "Si" Then
            D2 = D - 2 * Esp_Anillo
            Ag = Math.PI * (D ^ 2 ^ -D2 ^ 2) / 4
            RelA_E = D / Esp_Anillo
        End If

        Dim Ae As Single = D * 0.8 * D
        Dim Vc0 As Single = 0.17 * 0.75 * Math.Sqrt(fc) * Ag * 1000                                                   'C.11-3
        Dim Vs As Single = 0.75 * 2 * Ass * Fy * (0.8 * D) / (s * 1000)
        Dim Vn As Single

        Revision(1, 1) = "φVc"
        Revision(1, 2) = "Chequeo V2"
        Revision(1, 3) = "Chequeo V3"
        Revision(1, 4) = "φVc/Vu"

        For i = 0 To Lista_V2.Count - 1
            Nu = FT * Lista_Pu(i)
            Vc1 = 0.17 * 0.75 * (1 + (Nu / (14000 * Ag))) * Math.Sqrt(fc) * Ae * 1000                       'C.11-4
            Vc2 = 0.29 * Math.Sqrt(fc) * Ae * 1000 * Math.Sqrt(1 + (0.29 * Nu / (1000 * Ag)))
            Vc = Math.Min(Vc1, Vc0)

            If Opcion_Elemento = "Si" Then
                'Vc = RelA_E / (D * Esp_Anillo ^ 2)
            End If

            Vn = Vc + Vs
            Vuu = Math.Max(Lista_V2(i), Lista_V3(i))

            ' Vuu = 0 (pila sin combinaciones de cortante) → Vn/0 = Infinity y ClosedXML
            ' aborta la exportación con "Value can't be NaN or infinity".
            If Vuu <= 0 Then Continue For
            If Fmax > Vn / Vuu Then
                Fmax = Vn / Vuu
                Vu = Vuu
                Vnmax = Vn
                If Lista_V2(i) <= Vn And Lista_V3(i) <= Vn Then
                    Revision(1, 1) = Math.Round(Vc, 3)
                    Revision(1, 2) = "Cumple V2"
                    Revision(1, 3) = "Cumple V3"
                ElseIf Lista_V2(i) > Vn And Lista_V3(i) <= Vn Then
                    Revision(1, 1) = Math.Round(Vc, 3)
                    Revision(1, 2) = "No Cumple V2"
                    Revision(1, 3) = "Cumple V3"
                ElseIf Lista_V2(i) <= Vn And Lista_V3(i) > Vn Then
                    Revision(1, 1) = Math.Round(Vc, 3)
                    Revision(1, 2) = "Cumple V2"
                    Revision(1, 3) = "No Cumple V3"
                ElseIf Lista_V2(i) > Vn And Lista_V3(i) > Vn Then
                    Revision(1, 1) = Math.Round(Vc, 3)
                    Revision(1, 2) = "No Cumple V2"
                    Revision(1, 3) = "No Cumple V3"
                End If
            End If
        Next

        Revision(1, 4) = Math.Round(Fmax, 2)
        Revision(1, 5) = Math.Round(Vu, 3)
        Revision(1, 6) = Math.Round(Vs, 3)
        Revision(1, 7) = Math.Round(Vnmax, 3)
        ShearCheck = Revision
    End Function

    '---------------------------- CALCULO DE RELACIÓN CAPACIDAD/DEMANDA POR MEDIO DE RECTA DIAGONAL EN EL DI -----------------------
    Public Shared Function FDiagonal(ByVal Psol As Double, ByVal Msol As Double, ByVal Lista_Pn As List(Of Single), ByVal Lista_Mn As List(Of Single))
        Dim m_sol As Double
        Dim d_sol As Double
        If Msol > 0 Then
            m_sol = Psol / Msol
            d_sol = Math.Sqrt(Psol ^ 2 + Msol ^ 2)
        ElseIf Msol = 0 And Psol >= 0 Then
            m_sol = 9999
            d_sol = Psol
        ElseIf Msol = 0 And Psol < 0 Then
            m_sol = -9999
            d_sol = Psol
        End If
        Dim d_cap As Double
        For i = 0 To Lista_Pn.Count - 1
            Dim P1 As Double
            Dim P2 As Double
            Dim M1 As Double
            Dim M2 As Double
            If i <= Lista_Pn.Count - 2 Then
                P1 = Lista_Pn(i)
                P2 = Lista_Pn(i + 1)
                M1 = Lista_Mn(i)
                M2 = Lista_Mn(i + 1)
            End If
            Dim m_1 As Double
            Dim m_2 As Double
            If M1 = 0 Then
                m_1 = 9999
            Else
                m_1 = P1 / M1
            End If
            If M2 = 0 Then
                m_2 = -9999
            Else
                m_2 = P2 / M2
            End If
            If m_sol <= m_1 And m_sol >= m_2 Then
                Dim m As Double = (P1 - P2) / (M1 - M2)
                Dim x As Double = (P1 - m * M1) / (m_sol - m)
                Dim y As Double = m_sol * x
                d_cap = Math.Sqrt(x ^ 2 + y ^ 2)
                Exit For
            Else
                If Psol > 0 Then
                    d_cap = Math.Abs(Lista_Pn(0))
                Else
                    d_cap = Math.Abs(Lista_Pn(Lista_Pn.Count() - 1))
                End If
            End If
        Next
        Dim F = Math.Abs(d_cap / d_sol)
        FDiagonal = F
    End Function

    '---------------------------- CALCULO DE RELACIÓN CAPACIDAD/DEMANDA POR MEDIO DE CORTES HORIZONTALES EN EL DI -----------------------
    Public Shared Function FCorte(ByVal Psol As Double, ByVal Msol As Double, ByVal Lista_Pn As List(Of Single), ByVal Lista_Mn As List(Of Single))
        Dim F
        If Psol > Lista_Pn.Max Or Psol < Lista_Pn.Min Then
            F = 0
        Else
            Dim d_sol As Double = Msol
            Dim d_cap As Double
            For i = 0 To Lista_Pn.Count - 1
                Dim P1 As Double
                Dim P2 As Double
                Dim M1 As Double
                Dim M2 As Double
                If i <= Lista_Pn.Count - 2 Then
                    P1 = Lista_Pn(i)
                    P2 = Lista_Pn(i + 1)
                    M1 = Lista_Mn(i)
                    M2 = Lista_Mn(i + 1)
                End If

                Dim m As Double = (P1 - P2) / (M1 - M2)
                If P1 >= Psol And Psol > P2 Then
                    Dim x As Double = (Psol - P1) / m
                    d_cap = x + M1
                    Exit For
                End If
            Next

            If d_sol > 0 Then
                F = d_cap / d_sol
            Else
                F = 99
            End If
        End If
        FCorte = F
    End Function

End Class


' Parámetros de sección común compartidos por todas las pilas de un cálculo.
' Se lee UNA VEZ desde el UI y se propaga a cada Elemento_Pila via PilaService.CrearSeccionesDesdeParametros.
Public Structure ParametrosSeccionPila
    Public Df As Double
    Public Dc As Single
    Public L_Pila As Single
    Public Fc As Single
    Public EsHueca As Boolean
    Public EspAnillo As Single
    Public NBarraLong As String
    Public CantBarrasLong As Integer
    Public NBarraTrans As String
    Public SeparacionTrans As Single
End Structure
