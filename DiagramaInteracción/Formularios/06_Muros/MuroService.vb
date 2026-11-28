Imports System.Windows.Forms.DataVisualization.Charting
Imports ARCO.eNumeradores
Imports ARCO.Form_06_PagMuros
Imports ARCO.Funciones_00_Varias
'Imports Microsoft.Office.Interop.Word
Imports Colores = ARCO.ColoresProyecto

' Servicio de negocio del módulo Muros — NSR-10 (cortante, cuantías, elementos de borde,
' interacción P-M, factor capacidad/demanda) + renderizado de gráficos (planta, derivas,
' ALR, tw vs altura). Renombrado desde Funciones_Muros (agosto 2026) para alinear la
' arquitectura con VigaService / ColumnaService / PilaService.
Partial Public Class MuroService
    Public Shared proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto
    Public Shared Muro As New Muro

    Public Shared Function FuncionCorteLimite(ByVal tw As Single, ByVal Lw As Single, ByVal fc As Single, ByVal Vu As Single)

        Dim Resultados_Rho(3)

        Dim V_Lim As Single = 0.083 * tw * Lw * Math.Sqrt(fc) * 1000
        Dim Rho_L As Single = 0.0025
        Dim Rho_t As Single = 0.0025

        If V_Lim >= Vu Then
            Rho_L = 0.0012
            Rho_t = 0.002
        End If

        Resultados_Rho(0) = Rho_L * 100
        Resultados_Rho(1) = Rho_t * 100
        Resultados_Rho(2) = V_Lim

        FuncionCorteLimite = Resultados_Rho
    End Function

    Public Shared Function FuncionCortante(ByVal tw As Single, ByVal Lw As Single, ByVal fc As Single, ByVal Fy As Single, ByVal CuantiaH As Single, ByVal Vu As Single)

        Dim Revision(5)

        Dim Vs As Single = 0.75 * tw * Lw * CuantiaH * Fy * 1000
        Dim Vc As Single = 0.75 * 0.17 * tw * Lw * Math.Sqrt(fc) * 1000
        Dim Vn As Single = Vc + Vs
        ' Vu = 0 (muro sin combinaciones de cortante seleccionadas) → Vn/0 = Infinity
        ' y ClosedXML aborta con "Value can't be NaN or infinity".
        Dim F_ As Single = If(Vu > 0, CSng(Vn / Vu), 0)

        Revision(1) = Math.Round(Vc, 2)
        Revision(2) = Math.Round(Vs, 2)
        Revision(3) = Math.Round(Vn, 2)
        Revision(4) = Math.Round(F_, 2)

        FuncionCortante = Revision
    End Function

    Public Shared Function CalculoCuantia(ByVal tw As Single, ByVal Ref_Malla As String, ByVal Capas_1 As Integer, ByVal Sep_1 As Single, ByVal Ref_2 As String, ByVal Capas_2 As Integer, ByVal Sep_2 As Single)
        Dim mallaTipo As MallaTipo = StringToMallaTipo(Ref_Malla)

        Dim As_1 As Single = AceroMallas(mallaTipo)
        Dim As_2 As Single = AreaRefuerzo(Ref_2)

        Dim Rho_1 As Single = 0
        If Sep_1 > 0 Then
            Rho_1 = Capas_1 * (1 / Sep_1) * As_1 / (1000 * tw * 1000)
        End If

        Dim Rho_2 As Single = 0
        If Sep_2 > 0 Then
            Rho_2 = Capas_2 * (1 / Sep_2) * As_2 / (1000 * tw * 1000)
        End If

        CalculoCuantia = Rho_1 + Rho_2

    End Function

    Public Shared Function EB_C(ByVal Dis As eDisipasion, ByVal Du As Single, ByVal Hw As Single, ByVal Lw As Single)

        ' NSR-10 C.21.9.6.2: δu/hw no menor que 0.007 (hasta 2026-11-27 decía
        ' 0.0075). DMO: 0.0035, criterio de la empresa.
        Dim du_hw_Lim As Single = 0.007
        Dim du_hw As Single = Math.Max(Du / Hw, du_hw_Lim)

        If Dis = eDisipasion.DMO Then
            du_hw_Lim = 0.0035
            du_hw = Math.Max(Du / Hw, du_hw_Lim)
        End If

        Dim C_Lim As Single = Lw / (600 * du_hw)

        EB_C = C_Lim

    End Function

    Public Shared Function EB_Esf(ByVal Dis As eDisipasion, ByVal Hw As Single, ByVal Lw As Single, ByVal fc As Single, ByVal Esf_ As Single)

        Dim esf_max As Single = 0.2 * fc
        Dim esf_lim As Single = 0.15 * fc

        If Dis = eDisipasion.DMO Then
            esf_max = 0.3 * fc
            esf_lim = 0.22 * fc
        End If

        Dim Chequeo As String = "No requiere"

        ' El /0.9 es el umbral de aceptación de la empresa (UMBRAL_CD), no de la
        ' norma: requiere EB si σ supera 0.2·fc en más de la tolerancia.
        If Esf_ > esf_max / 0.9 Then
            Chequeo = "Requiere"
        End If
        Dim Revision(3)

        Revision(0) = Chequeo
        Revision(1) = esf_max
        Revision(2) = esf_lim

        EB_Esf = Revision

    End Function


    Public Shared Function AceroMallas(ByVal malla As MallaTipo) As Single
        If MallaData.MallaAreas.ContainsKey(malla) Then
            Return MallaData.MallaAreas(malla)
        Else
            Throw New ArgumentOutOfRangeException("malla", "Tipo de malla no soportado")
        End If
    End Function

    ''' <summary>
    ''' Convierte el texto del combo de malla al enum. Acepta "D-84" y "D-084"
    ''' (el combo de Información Muro ofrece "D-084"; hasta 2026-11-28 solo se
    ''' aceptaba "D-84" y esa malla lanzaba ArgumentOutOfRangeException al guardar).
    ''' Vacío o Nothing = None. Un texto desconocido sí es error.
    ''' </summary>
    Public Shared Function StringToMallaTipo(ByVal mallaString As String) As MallaTipo
        Dim t As String = If(mallaString, "").Trim().ToUpperInvariant()
        If t = "" OrElse t = "NONE" Then Return MallaTipo.None
        Dim num As Integer
        If t.StartsWith("D-") AndAlso Integer.TryParse(t.Substring(2), num) Then
            Dim tipo As MallaTipo
            If [Enum].TryParse("D_" & num.ToString(), tipo) AndAlso MallaData.MallaAreas.ContainsKey(tipo) Then Return tipo
        End If
        Throw New ArgumentOutOfRangeException("mallaString", "Cadena de malla no soportada: " & mallaString)
    End Function

    ' Separación de los alambres virtuales con que la malla entra al diagrama P-M.
    ' Las mallas D-xxx de catálogo son de 15 × 15 cm.
    Public Const SEP_ALAMBRE_MALLA As Single = 0.15F
    ' Recubrimiento al eje del alambre en los extremos del muro [m].
    Private Const REC_MALLA As Single = 0.05F

    ''' <summary>
    ''' Malla electrosoldada vertical de la sección como "barras" para el
    ''' diagrama de interacción: un alambre virtual cada ~0.15 m a lo largo de Lw,
    ''' en el eje del muro (1 capa) o repartida en las dos caras (2+ capas).
    ''' El área total es Acero_T·Lw, LA MISMA que suma la cuantía (AsT_*_Col),
    ''' así que cuantía y diagrama ven el mismo acero.
    ''' fy de la malla = FY_MALLA (490 MPa, criterio de la empresa 2026-11-28);
    ''' las barras siguen con FY_DIAGRAMA_MUROS (420). Cada alambre lleva su fy
    ''' en RefuerzoSimple.Fy y el motor lo respeta barra por barra.
    ''' Hasta 2026-11-28 la malla entraba en la cuantía pero NO en el diagrama:
    ''' un muro solo con malla no tenía diagrama y su C/D quedaba en 100.
    ''' </summary>
    Public Shared Function BarrasMalla(sec As SeccionMuro) As List(Of RefuerzoSimple)
        Dim l As New List(Of RefuerzoSimple)
        If sec Is Nothing OrElse sec.Malla Is Nothing OrElse sec.Malla.Capas <= 0 Then Return l
        Dim tipo As MallaTipo = sec.Malla.Tipo_Malla
        If tipo = MallaTipo.None AndAlso Not String.IsNullOrWhiteSpace(sec.Malla.Malla) Then
            Try
                tipo = StringToMallaTipo(sec.Malla.Malla)
            Catch
                Return l
            End Try
        End If
        If tipo = MallaTipo.None OrElse Not MallaData.MallaAreas.ContainsKey(tipo) Then Return l
        Dim areaCapa As Single = MallaData.MallaAreas(tipo)          ' mm²/m por capa
        Dim B As Single = sec.tw_Planos, H As Single = sec.Lw_Planos
        If areaCapa <= 0 OrElse H <= 2 * REC_MALLA OrElse B <= 0 Then Return l

        Dim largo As Single = H - 2 * REC_MALLA
        Dim n As Integer = Math.Max(2, CInt(Math.Round(largo / SEP_ALAMBRE_MALLA)) + 1)
        Dim asTotal As Single = areaCapa * sec.Malla.Capas * H          ' mm²
        Dim xs As Single() = If(sec.Malla.Capas = 1, {0.0F}, {-(B / 2 - 0.025F), B / 2 - 0.025F})
        Dim asAlambre As Single = asTotal / (n * xs.Length)
        Dim db As Single = CSng(Math.Sqrt(4 * asAlambre / Math.PI))     ' mm
        Dim nombre As String = If(String.IsNullOrWhiteSpace(sec.Malla.Malla), tipo.ToString(), sec.Malla.Malla)
        For k = 0 To n - 1
            Dim y As Single = -H / 2 + REC_MALLA + k * largo / (n - 1)
            For Each x In xs
                l.Add(New RefuerzoSimple(0, nombre, db, asAlambre, x, y) With {.Fy = FY_MALLA})
            Next
        Next
        Return l
    End Function

    ''' <summary>
    ''' Refuerzo con que se arma el diagrama P-M y el eje neutro c de la sección:
    ''' barras verticales (ListaRefuerzoCompleto_Top/Bot) + malla (BarrasMalla).
    ''' Las listas guardadas NO incluyen la malla (el visor dibuja solo barras).
    ''' </summary>
    Public Shared Function RefuerzoParaDI(sec As SeccionMuro, esTop As Boolean) As List(Of RefuerzoSimple)
        If sec Is Nothing Then Return New List(Of RefuerzoSimple)
        Dim barras = If(If(esTop, sec.ListaRefuerzoCompleto_Top, sec.ListaRefuerzoCompleto_Bot), New List(Of RefuerzoSimple)())
        Dim malla = BarrasMalla(sec)
        If malla.Count = 0 Then Return barras
        Return barras.Concat(malla).ToList()
    End Function

    Public Shared Function Acero_Barras(ByVal Barra As BarraTipo) As Single
        If BarraData.BarraAreas.ContainsKey(Barra) Then
            Return BarraData.BarraAreas(Barra)
        Else
            Throw New ArgumentOutOfRangeException("malla", "Tipo de malla no soportado")
        End If
    End Function

    Public Shared Function StringToBarraTipo(ByVal BarraString As String) As BarraTipo
        Select Case BarraString
            Case "#2"  : Return BarraTipo.Num_2
            Case "#3"  : Return BarraTipo.Num_3
            Case "#4"  : Return BarraTipo.Num_4
            Case "#5"  : Return BarraTipo.Num_5
            Case "#6"  : Return BarraTipo.Num_6
            Case "#7"  : Return BarraTipo.Num_7
            Case "#8"  : Return BarraTipo.Num_8
            Case "#10" : Return BarraTipo.Num_10
            Case "None" : Return BarraTipo.None
            Case Else  : Return BarraTipo.None
        End Select
    End Function

    Public Shared Function AceroH_EB(ByVal Dis As eDisipasion, ByVal E_Borde As SeccionMuro.ElementoBorde, ByVal tw As Single, ByVal fc As Single, ByVal fy As Single)

        Dim Resultados(2)

        Dim dbl As Single
        Dim dbe As Single = Math.Sqrt(AreaRefuerzo(E_Borde.RefH.Acero) * 4 / Math.PI)

        If E_Borde.Barras_L.Barras_2 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#2") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_3 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#3") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_4 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#4") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_5 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#5") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_6 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#6") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_7 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#7") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_8 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#8") * 4 / Math.PI)
        ElseIf E_Borde.Barras_L.Barras_10 > 0 Then
            dbl = Math.Sqrt(AreaRefuerzo("#10") * 4 / Math.PI)
        End If

        Dim s0 As Single = Math.Min(Math.Min(8 * dbl, 16 * dbe), Math.Min(tw * 1000 / 2, 150))

        Dim bc As Single = tw - 0.08
        Dim hc As Single = E_Borde.L_EB - 0.08

        Dim Ag As Single = tw * E_Borde.L_EB
        Dim Ach As Single = bc * hc
        Dim s As Single = E_Borde.RefH.Separacion

        If s = 0 And E_Borde.Tipo_EB_Req = "Especial" Then
            hc = E_Borde.L_EB_Req - 0.08
            s = Math.Min(tw / 2, 0.15)
        End If

        'Dim Ash1 As Single = 0.3 * s * bc * fc * ((Ag / Ach) - 1) / fy
        Dim Ash2 As Single = 0.09 * s * hc * fc / fy
        If Dis = eDisipasion.DMO Then
            Ash2 = 0.06 * s * hc * fc / fy
        End If

        Dim Ash As Single = Ash2 * 1000000

        Resultados(0) = s0
        Resultados(1) = Ash

        AceroH_EB = Resultados

    End Function


    Public Sub Obtencion_Macroparametros(ByVal Proyecto As Proyecto)





    End Sub


    ' Intersección de rayo desde origen en dirección (Md, Pd) con la envolvente.
    ' Retorna t tal que el punto de intersección es (t*Md, t*Pd).
    ' Factor = t: si t < 1 la demanda supera la capacidad; si t > 1 está dentro.
    Public Shared Function FactorInteraccionDireccion(Md As Single, Pd As Single,
                                                        Lista_Mn As List(Of Single),
                                                        lista_Pn As List(Of Single)) As Single
        Dim t_mejor As Single = 100

        For i As Integer = 0 To Lista_Mn.Count - 2
            Dim M1 As Single = Lista_Mn(i)
            Dim P1 As Single = lista_Pn(i)
            Dim dM As Single = Lista_Mn(i + 1) - M1
            Dim dP As Single = lista_Pn(i + 1) - P1

            ' Denominador del sistema rayo (t*Md, t*Pd) vs segmento (M1+s*dM, P1+s*dP)
            Dim denom As Single = Pd * dM - Md * dP
            If Math.Abs(denom) < 1.0E-9F Then Continue For

            Dim t As Single = (P1 * dM - M1 * dP) / denom
            If t <= 0 Then Continue For

            ' Parámetro s en el segmento
            Dim s As Single = If(Math.Abs(dM) >= Math.Abs(dP),
                                 If(Math.Abs(dM) > 1.0E-10F, (t * Md - M1) / dM, 0),
                                 If(Math.Abs(dP) > 1.0E-10F, (t * Pd - P1) / dP, 0))

            If s >= -0.001F AndAlso s <= 1.001F AndAlso t < t_mejor Then
                t_mejor = t
            End If
        Next

        Return t_mejor
    End Function

    ' fy con el que se arma el diagrama de muros (el mismo que usan
    ' SRectangular / "Ver Sección Muro").
    Public Const FY_DIAGRAMA_MUROS As Single = 420.0F
    ''' <summary>
    ''' Capas (cortinas) en que se reparten las barras VERTICALES de la sección.
    ''' La tabla de Información Muro no tiene columna propia, así que se toma:
    ''' capas del refuerzo horizontal → si es 0, capas de la malla → si también
    ''' es 0, 2 si el total de barras es par (1 si es impar o hay una sola).
    ''' Hasta 2026-11-28 se usaban solo las capas del horizontal: con esa celda en
    ''' 0 (muro con malla como horizontal) las barras verticales NO entraban al
    ''' diagrama aunque estuvieran puestas.
    ''' </summary>
    Public Shared Function CapasVerticales(capasHorizontal As Integer, capasMalla As Integer, totalBarras As Integer) As Integer
        If capasHorizontal > 0 Then Return capasHorizontal
        If capasMalla > 0 Then Return capasMalla
        If totalBarras >= 2 AndAlso totalBarras Mod 2 = 0 Then Return 2
        Return 1
    End Function

    ' fy de la malla electrosoldada [MPa] (criterio de la empresa, 2026-11-28).
    Public Const FY_MALLA As Single = 490.0F

    ''' <summary>
    ''' ÚNICO punto donde se arma el diagrama de interacción de una sección de
    ''' muro (Top y Bot) y su C/D. Lo usan el cálculo de Información Muro (las
    ''' dos pasadas) y "Ver Diagrama P-M"; "Ver Sección Muro" usa el mismo motor
    ''' (Funcion_Diagrama_Interaccion) con los mismos parámetros.
    ''' Hasta 2026-11-27 "Ver Diagrama P-M" dibujaba las listas GUARDADAS en el
    ''' .esm: un proyecto calculado antes de un cambio del motor mostraba el
    ''' diagrama viejo mientras "Ver Sección Muro" mostraba el nuevo.
    ''' </summary>
    Public Shared Sub ActualizarDiagramaYFactor(sec As SeccionMuro, combosDiseno As IEnumerable(Of String))
        If sec Is Nothing Then Return
        Dim B = sec.tw_Planos, H = sec.Lw_Planos

        Dim rT = Funcion_Diagrama_Interaccion(B, H, RefuerzoParaDI(sec, True), sec.fc, FY_DIAGRAMA_MUROS, 200000, 0)
        sec.Lista_Mn_Top = rT.Item1 : sec.Lista_Pn_Top = rT.Item2
        sec.Lista_M_Top = rT.Item3 : sec.Lista_P_Top = rT.Item4

        Dim rB = Funcion_Diagrama_Interaccion(B, H, RefuerzoParaDI(sec, False), sec.fc, FY_DIAGRAMA_MUROS, 200000, 0)
        sec.Lista_Mn_Bot = rB.Item1 : sec.Lista_Pn_Bot = rB.Item2
        sec.Lista_M_Bot = rB.Item3 : sec.Lista_P_Bot = rB.Item4

        Dim setD As New HashSet(Of String)(If(combosDiseno, Enumerable.Empty(Of String)()))
        Dim combos = If(sec.Lista_Combinaciones, New List(Of SeccionMuro.Fuerzas_Elementos)()).
                     Where(Function(p) setD.Contains(p.Name)).ToList()

        Dim fT = CalculoFactorCapacidad(combos, sec.Lista_Mn_Top, sec.Lista_Pn_Top, esTop:=True)
        sec.Combinacion_Demanda_Flexo_Top = fT.Item1 : sec.Factor_Demanda_Flexo_Top = fT.Item2
        Dim fB = CalculoFactorCapacidad(combos, sec.Lista_Mn_Bot, sec.Lista_Pn_Bot, esTop:=False)
        sec.Combinacion_Demanda_Flexo_Bot = fB.Item1 : sec.Factor_Demanda_Flexo_Bot = fB.Item2
    End Sub

    ''' <summary>
    ''' Demanda (Mu, Pu) de una combinación para el diagrama de interacción de la
    ''' sección Top o Bot. Pu con signo ARCO: compresión &gt; 0, tracción &lt; 0
    ''' (el diagrama llega hasta Pmin = −fy·As). Mu en valor absoluto: el muro es
    ''' simétrico y el diagrama se dibuja en el semiplano M ≥ 0.
    ''' Hasta 2026-11-27 se usaba .P = máx(|P_top|, |P_bot|): una combinación en
    ''' tracción se evaluaba como compresión, que por debajo del punto balanceado
    ''' AUMENTA φMn → C/D del lado no conservador. En .esm viejos (sin
    ''' P_ConSigno) se mantiene el comportamiento anterior hasta reimportar.
    ''' </summary>
    Public Shared Function DemandaPM(c As SeccionMuro.Fuerzas_Elementos, esTop As Boolean) As (Mu As Single, Pu As Single)
        If c Is Nothing Then Return (0, 0)
        If c.TieneFuerzasConSigno AndAlso c.P_ConSigno Then
            Return If(esTop, (Math.Abs(c.M3_Top), c.P_Top), (Math.Abs(c.M3_Bot), c.P_Bot))
        End If
        Return (Math.Abs(c.M3), c.P)
    End Function

    Public Shared Function CalculoFactorCapacidad(solicitaciones As List(Of SeccionMuro.Fuerzas_Elementos),
                                                   Lista_Mn As List(Of Single),
                                                   lista_Pn As List(Of Single),
                                                   Optional esTop As Boolean = True) As (String, Single)
        Dim Factor_demanda As Single = 100
        Dim Solicitacion_Pr As String = ""

        If solicitaciones Is Nothing OrElse solicitaciones.Count = 0 OrElse
           Lista_Mn Is Nothing OrElse Lista_Mn.Count < 2 Then
            Return (If(solicitaciones IsNot Nothing AndAlso solicitaciones.Count > 0,
                       solicitaciones(0).Name, ""), Factor_demanda)
        End If

        For Each solicitacion As SeccionMuro.Fuerzas_Elementos In solicitaciones
            If solicitacion Is Nothing Then Continue For

            Dim dem = DemandaPM(solicitacion, esTop)
            Dim Md As Single = dem.Mu
            Dim Pd As Single = dem.Pu
            If Md < 0.0001F Then Continue For

            Dim Factor As Single = FactorInteraccionDireccion(Md, Pd, Lista_Mn, lista_Pn)

            If Factor < Factor_demanda Then
                Factor_demanda = Factor
                Solicitacion_Pr = solicitacion.Name
            End If
        Next

        If String.IsNullOrEmpty(Solicitacion_Pr) Then Solicitacion_Pr = solicitaciones(0).Name

        Return (Solicitacion_Pr, Factor_demanda)
    End Function

    Public Shared Function RectaCapacidadDemanda(solicitacion As SeccionMuro.Fuerzas_Elementos,
                                                  Lista_Mn As List(Of Single),
                                                  lista_Pn As List(Of Single)) As (List(Of Single), List(Of Single))
        Dim List_X As New List(Of Single)
        Dim List_Y As New List(Of Single)
        List_X.Add(0) : List_Y.Add(0)

        If solicitacion Is Nothing OrElse Lista_Mn Is Nothing OrElse Lista_Mn.Count < 2 Then
            Return (List_X, List_Y)
        End If

        Dim Md As Single = Math.Abs(solicitacion.M3)
        Dim Pd As Single = solicitacion.P
        If Md < 0.0001F Then Return (List_X, List_Y)

        Dim t As Single = FactorInteraccionDireccion(Md, Pd, Lista_Mn, lista_Pn)

        If t < 100 Then
            List_X.Add(t * Md)
            List_Y.Add(t * Pd)
        End If

        Return (List_X, List_Y)
    End Function





End Class
