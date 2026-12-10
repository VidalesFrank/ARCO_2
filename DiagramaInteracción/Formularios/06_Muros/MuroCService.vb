Imports ARCO.Funciones_10_AnalisisSeccion

' ════════════════════════════════════════════════════════════════════════════
'  MuroCService — cálculo del eje neutro c por combinación de diseño
'
'  Para cada combinación cargada en Seccion.Lista_Combinaciones (filtrada por
'  las de diseño del usuario) calcula el c de la sección Top/Bot con el motor
'  AnalisisSeccionV2Service.CalcularEjeNeutroDadoP (bisección exacta sobre las
'  ecuaciones del DI) y devuelve el c máximo con su combinación gobernante.
'
'  Convenciones de entrada:
'   • P, M3, V2 legacy en Seccion.Lista_Combinaciones son máximos absolutos
'     entre Top y Bot. P_Top / P_Bot llevan SIGNO: compresión > 0, tracción < 0
'     (se invierte el P de ETABS al importar; ver Fuerzas_Elementos.P_ConSigno).
'     Antes de 2026-11-27 se guardaban en valor absoluto y una tracción por
'     volcamiento se calculaba como compresión, inflando c y σ.
'   • Compresión → P > 0 en la convención del motor (coincide con la del DI).
'   • El refuerzo de muro es simétrico respecto al centro de Lw, por lo que
'     c en el borde comprimido es el mismo sin importar el signo de M3.
'     Se asigna el mismo c a los bordes I y D.
'   • B del motor = tw (espesor), H del motor = Lw (dirección de flexión).
' ════════════════════════════════════════════════════════════════════════════
Public Module MuroCService

    Public Class ResultadoC
        Public C_Max As Single              ' m — profundidad del eje neutro máxima
        Public Combo_Gobernante As String   ' nombre de la combinación crítica
        Public Pu_Gob As Single             ' kN — Pu de la combinación gobernante
        Public Mu_Gob As Single             ' kN·m — Mu de la combinación gobernante
        Public Vu_Gob As Single             ' kN — Vu de la combinación gobernante
    End Class

    ' Detalle de una combinación (para auditoría): el c que arrojó junto con
    ' sus fuerzas, Lh y los componentes del mínimo prescriptivo LV.
    ' EsGobernanteC = True en la que dio el c máximo (activa EB).
    ' EsGobernanteLV = True en la que dio el LV_prescr máximo (gobierna la
    '                 longitud vertical si opt_Aplicar_LwMu4Vu está activo).
    Public Class DetalleCombinacion
        Public Combo As String
        Public Pu As Single          ' kN
        Public Mu As Single          ' kN·m
        Public Vu As Single          ' kN
        Public c As Single           ' m
        Public Lh As Single          ' m = max(c - 0.1·Lw, c/2)
        Public Lw As Single          ' m — longitud en planta de la sección
        Public MuSobre4Vu As Single  ' m = Mu/(4·Vu); si Vu ≈ 0 se deja 0
        Public LvPrescr As Single    ' m = max(Lw, Mu/4Vu)
        ' Sigma legacy = peor caso del instante (|M|): coincide con σ_I o σ_D
        ' según qué borde esté comprimido en esa combinación.
        Public Sigma As Single       ' MPa — esfuerzo máximo de compresión
        ' Con signo real:
        '   Sigma_I = P/A − 6M/(tw·Lw²)     Sigma_D = P/A + 6M/(tw·Lw²)
        ' (M con su signo real; M>0 comprime D). Un valor puede salir negativo
        ' si ese borde está en tracción bajo esa combinación.
        Public Sigma_I As Single     ' MPa — σ real en borde izquierdo
        Public Sigma_D As Single     ' MPa — σ real en borde derecho
        Public MomentoConSigno As Single   ' kN·m — M3 con signo real usado en el cálculo
        Public EsGobernanteC As Boolean
        Public EsGobernanteLV As Boolean
        ' True si la combinación es de sismo en la dirección del muro y por lo
        ' tanto entra al c del criterio por deformaciones (solo DetalleAuditoria).
        Public EntraEnC As Boolean = True
        ' Alias para compat con código previo que leía EsGobernante.
        Public Property EsGobernante As Boolean
            Get
                Return EsGobernanteC
            End Get
            Set(value As Boolean)
                EsGobernanteC = value
            End Set
        End Property
    End Class

    ' ─────────────────────────────────────────────────────────────────────
    '  Resuelve el conjunto de combinaciones para los chequeos de resistencia
    '  del muro (flexo-compresión, cortante, elementos de borde).
    '
    '  Usa ListA_Combinaciones_Design — nombre heredado, pero representa el
    '  conjunto UNIFICADO "Combinaciones de análisis". El usuario es responsable
    '  de seleccionar combinaciones adecuadas (preferiblemente puras, sin
    '  envolventes, para no sobreestimar c).
    ' ─────────────────────────────────────────────────────────────────────
    Public Function ResolverCombinacionesEB(muros As cMuros) As List(Of String)
        If muros Is Nothing Then Return New List(Of String)()
        Return If(muros.ListA_Combinaciones_Design, New List(Of String)())
    End Function

    ' ── Convención de signos de P ──────────────────────────────────────
    ' ETABS (Pier Forces):  P < 0 = COMPRESIÓN,  P > 0 = tracción.
    ' ARCO (P_Top/P_Bot, motor de c, σ): compresión > 0, tracción < 0.
    ' La importación de muros pasa por aquí y SOLO por aquí. No invertir en
    ' ningún otro lado: Importar_Datos_de_Excel deja el valor crudo (la
    ' inversión de Funciones_00_Varias es de Pilas, otro camino).
    Public Function PDesdeETABS(pEtabs As Single) As Single
        Return -pEtabs
    End Function

    ' Combinaciones del criterio por ESFUERZOS (C.21.9.6.3): todas las de diseño.
    Public Function ResolverCombinacionesEsfuerzo(muros As cMuros) As List(Of String)
        Return ResolverCombinacionesEB(muros)
    End Function

    ' Combinaciones para c del criterio por DEFORMACIONES (C.21.9.6.2): solo
    ' las de sismo principal en la dirección del muro (ver
    ' MuroCombinacionesCService). OJO: una lista VACÍA aquí significa "no hay
    ' combinaciones consistentes con δu" — NO pasarla a DetalleCombinaciones,
    ' que interpreta vacío como "todas". Usar CalcularC_SeccionPorDireccion.
    Public Function ResolverCombinacionesC(muros As cMuros, direccion As eNumeradores.eDireccion) As List(Of String)
        If muros Is Nothing Then Return New List(Of String)()
        Return muros.CombinacionesC(direccion)
    End Function

    ' σ que decide el criterio por esfuerzos de un borde, según la fuente elegida
    ' (Opt_Fuente_C_Chequeo). Única definición: la usan el veredicto
    ' (VerificarMuro) y la tabla de resultados, para que muestren lo mismo.
    ' ARCO "calculó" ese lado si dejó combinación gobernante (Combo_Esf_*); si
    ' no (sin refuerzo o sin combinaciones), se cae al valor de ETABS.
    Public Function SigmaChequeo(sec As SeccionMuro, esIzquierdo As Boolean,
                                 esTop As Boolean, usarARCO As Boolean) As Single
        If sec Is Nothing Then Return 0
        Dim arcoCalculo = Not String.IsNullOrEmpty(If(esTop, sec.Combo_Esf_Top, sec.Combo_Esf_Bot))
        If usarARCO AndAlso arcoCalculo Then
            If esTop Then Return If(esIzquierdo, sec.Esf_I_Top_ARCO, sec.Esf_D_Top_ARCO)
            Return If(esIzquierdo, sec.Esf_I_Bot_ARCO, sec.Esf_D_Bot_ARCO)
        End If
        If esTop Then Return If(esIzquierdo, sec.Esf_I_Top, sec.Esf_D_Top)
        Return If(esIzquierdo, sec.Esf_I_Bot, sec.Esf_D_Bot)
    End Function

    ' LV por demanda, NSR-10 C.21.9.6.2(b): máx(Lw, Mu/(4·Vu)) en la sección de base, con el
    ' Mu y el Vu de la combinación que gobierna c. Única definición: la usan el mínimo
    ' prescriptivo (AcumularLVEB) y, con Opt_LV_Reporte_Demanda, LvRequerido.
    ' Cotas defensivas:
    '   • Si Vu < umbral (1% de V_max_sísmico o 1 kN), ignorar Mu/(4·Vu)
    '     porque la combinación gobernante tiene cortante despreciable y la
    '     fórmula pierde sentido físico. Se usa solo Lw.
    '   • Se topa con Hw (altura total del muro). Nunca puede exceder
    '     la altura real; valores mayores son artefacto numérico.
    Public Function LvPorDemanda(muro As Muro) As Single
        Dim secBase = muro?.Lista_Secciones?.Where(Function(s) s IsNot Nothing).OrderBy(Function(s) s.Coor_Z_Bot).FirstOrDefault()
        If secBase Is Nothing Then Return 0
        Dim Mu As Single = Math.Max(secBase.Mu_Gob_Top, secBase.Mu_Gob_Bot)
        Dim Vu As Single = Math.Max(secBase.Vu_Gob_Top, secBase.Vu_Gob_Bot)

        Dim umbralVu As Single = Math.Max(1.0F, 0.01F * muro.Vmax_S)
        Dim lv As Single = secBase.Lw_Planos
        If Vu > umbralVu Then lv = Math.Max(lv, Mu / (4.0F * Vu))
        If muro.Hw > 0 Then lv = Math.Min(lv, muro.Hw)
        Return lv
    End Function

    ' ── LV requerido y veredicto: ÚNICA lectura para pantalla, Excel y .docx ─────
    ' No leer LV_EB_*_Req_* directamente en una vista: porDemanda = cMuros.LvReportePorDemanda().

    Public Const NOTA_LV_DEMANDA As String =
        "LV requerido calculado por demanda: máx(Lw, Mu/(4·Vu)) en la base del muro (NSR-10 C.21.9.6.2), solo donde se requiere elemento de borde por deformaciones. " &
        "No es la suma de las alturas de los pisos que lo requieren."

    ''' <summary>LV por deformaciones de un extremo: suma de pisos o, por demanda, LvPorDemanda si requiere (0 si no).</summary>
    Public Function LvReqDeformaciones(m As Muro, izquierdo As Boolean, porDemanda As Boolean) As Single
        Dim req = If(izquierdo, m.LV_EB_I_Req_Def, m.LV_EB_D_Req_Def)
        If porDemanda AndAlso req > 0 Then Return LvPorDemanda(m)
        Return req
    End Function

    ''' <summary>LV por esfuerzos de un extremo. Por demanda es 0: esa opción exige el método por deformaciones.</summary>
    Public Function LvReqEsfuerzos(m As Muro, izquierdo As Boolean, porDemanda As Boolean) As Single
        If porDemanda Then Return 0
        Return If(izquierdo, m.LV_EB_I_Req_Esf, m.LV_EB_D_Req_Esf)
    End Function

    ''' <summary>LV requerido que decide: el mayor de los dos criterios.</summary>
    Public Function LvRequerido(m As Muro, izquierdo As Boolean, porDemanda As Boolean) As Single
        Return Math.Max(LvReqDeformaciones(m, izquierdo, porDemanda), LvReqEsfuerzos(m, izquierdo, porDemanda))
    End Function

    ''' <summary>LV colocado / requerido ≥ UMBRAL_CD, o no se requiere.</summary>
    Public Function CumpleLv(m As Muro, izquierdo As Boolean, porDemanda As Boolean) As Boolean
        Dim req As Double = LvRequerido(m, izquierdo, porDemanda)
        If req <= 0 Then Return True
        Return CDbl(If(izquierdo, m.LV_EB_I_Col_Esp, m.LV_EB_D_Col_Esp)) / req >= Funciones_00_Varias.UMBRAL_CD
    End Function

    ' Detalle para la auditoría: TODAS las combinaciones de diseño (para ver σ
    ' de cada una), pero el c gobernante se elige solo entre las de sismo en la
    ' dirección del muro — el mismo que usa VerificarMuro.
    Public Function DetalleAuditoria(sec As SeccionMuro, muros As cMuros,
                                     refuerzo As List(Of RefuerzoSimple),
                                     esTop As Boolean) As List(Of DetalleCombinacion)
        Dim det = DetalleCombinaciones_UnLado(sec, ResolverCombinacionesEsfuerzo(muros), refuerzo, esTop)
        If det.Count = 0 OrElse sec Is Nothing Then Return det
        Dim setC As New HashSet(Of String)(
            ResolverCombinacionesC(muros, sec.Direccion_Muro).Select(Function(c) NombreBase(c)))
        For Each d In det
            d.EntraEnC = setC.Contains(d.Combo)
            d.EsGobernanteC = False
        Next
        Dim gob = det.Where(Function(d) d.EntraEnC).OrderByDescending(Function(d) d.c).FirstOrDefault()
        If gob IsNot Nothing Then gob.EsGobernanteC = True
        Return det
    End Function

    ' c por dirección. Devuelve False (y cTop/cBot = Nothing) si no hay
    ' combinaciones de sismo en la dirección del muro.
    Public Function CalcularC_SeccionPorDireccion(sec As SeccionMuro,
                                                  muros As cMuros,
                                                  ByRef cTop As ResultadoC,
                                                  ByRef cBot As ResultadoC) As Boolean
        cTop = Nothing : cBot = Nothing
        If sec Is Nothing Then Return False
        Dim combos = ResolverCombinacionesC(muros, sec.Direccion_Muro)
        If combos.Count = 0 Then Return False
        CalcularC_Seccion(sec, combos, cTop, cBot)
        Return True
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Calcula c_max para la sección Top y Bot de UNA SeccionMuro.
    '  Devuelve el par (Top, Bot). Si no hay refuerzo o no hay combos,
    '  C_Max = 0 y Combo_Gobernante = "".
    ' ─────────────────────────────────────────────────────────────────────
    Public Sub CalcularC_Seccion(sec As SeccionMuro,
                                  combosDiseno As List(Of String),
                                  ByRef cTop As ResultadoC,
                                  ByRef cBot As ResultadoC)

        cTop = CalcularC_UnLado(sec, combosDiseno, MuroService.RefuerzoParaDI(sec, True), esTop:=True)
        cBot = CalcularC_UnLado(sec, combosDiseno, MuroService.RefuerzoParaDI(sec, False), esTop:=False)
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  c_max para un lado (Top o Bot) de la sección, recorriendo las
    '  combinaciones de diseño seleccionadas por el usuario.
    ' ─────────────────────────────────────────────────────────────────────
    Public Function CalcularC_UnLado(sec As SeccionMuro,
                                      combosDiseno As List(Of String),
                                      refuerzo As List(Of RefuerzoSimple),
                                      Optional esTop As Boolean = True) As ResultadoC

        Dim detalle = DetalleCombinaciones_UnLado(sec, combosDiseno, refuerzo, esTop)
        Dim r As New ResultadoC With {.C_Max = 0, .Combo_Gobernante = ""}
        Dim gob = detalle.FirstOrDefault(Function(d) d.EsGobernante)
        If gob IsNot Nothing Then
            r.C_Max = gob.c
            r.Combo_Gobernante = gob.Combo
            r.Pu_Gob = gob.Pu
            r.Mu_Gob = gob.Mu
            r.Vu_Gob = gob.Vu
        End If
        Return r
    End Function

    ' Detalle por combinación base — una entrada por combo base (sin sufijo Max/Min).
    '
    ' ETABS reporta Max y Min en Pier Forces como extremos POR COMPONENTE de la
    ' misma combinación. Esos extremos NO son necesariamente simultáneos — el
    ' Pu_max y el Mu_max pueden venir de pasos distintos. Para el chequeo de EB
    ' se construye una envolvente conservadora:
    '
    '   • Pu   = max( |P_Top/Bot| )  entre los instantes del grupo.
    '   • M3   = M3 con signo del instante con mayor |M3|. Se usa |M3| para c
    '            y el signo para el borde (M3>0 → comprime D; M3<0 → comprime I).
    '   • Vu   = max( |V2| ).
    '   • c    = AnalisisSeccionV2Service.CalcularEjeNeutroDadoP(Pu, |M3|).
    '   • σ_D  = Pu/A + 6·M3+_max/(t·L²)    con M3+_max = max de los M3 positivos.
    '   • σ_I  = Pu/A + 6·|M3−_min|/(t·L²)  con M3−_min = min de los M3 negativos
    '            (su valor absoluto). Si no hay M3 negativo en el grupo, σ_I = σ_base.
    '
    ' Resultado: una fila por combo base (ej. "(28_d) 1.2CM+...+1.6H") con el
    ' peor P combinado con el peor M, borde D y borde I evaluados cada uno con
    ' el momento que los comprime máximamente.
    Public Function DetalleCombinaciones_UnLado(sec As SeccionMuro,
                                                 combosDiseno As List(Of String),
                                                 refuerzo As List(Of RefuerzoSimple),
                                                 Optional esTop As Boolean = True) As List(Of DetalleCombinacion)

        Dim lista As New List(Of DetalleCombinacion)()
        If sec Is Nothing Then Return lista
        If refuerzo Is Nothing OrElse refuerzo.Count = 0 Then Return lista
        If sec.Lista_Combinaciones Is Nothing OrElse sec.Lista_Combinaciones.Count = 0 Then Return lista

        Dim B As Single = sec.tw_Planos
        Dim H As Single = sec.Lw_Planos
        If B <= 0 OrElse H <= 0 Then Return lista

        Dim fc As Single = sec.fc
        Dim fy As Single = If(sec.fy > 0, sec.fy, 420.0F)
        Dim Es As Single = 200000.0F
        Dim rec As Single = 0.04F
        Dim Ag As Single = B * H

        Dim combosSet As New HashSet(Of String)()
        If combosDiseno IsNot Nothing Then
            For Each c In combosDiseno : combosSet.Add(c) : Next
        End If

        Dim combosFiltradas = sec.Lista_Combinaciones.Where(
            Function(c) combosSet.Count = 0 OrElse combosSet.Contains(c.Name)).ToList()

        ' Agrupar por nombre base (quita sufijo Max/Min).
        Dim grupos = combosFiltradas.GroupBy(Function(c) NombreBase(c.Name))

        For Each g In grupos
            Dim instantes = g.ToList()

            ' Para cada instante, extraer (Pu, M_signed, V_signed) según esTop.
            Dim datos = instantes.Select(Function(c) New With {
                .Pu = If(c.TieneFuerzasConSigno, If(esTop, c.P_Top, c.P_Bot), Math.Abs(c.P)),
                .M = If(c.TieneFuerzasConSigno, If(esTop, c.M3_Top, c.M3_Bot), c.M3),
                .V = If(c.TieneFuerzasConSigno, If(esTop, c.V2_Top, c.V2_Bot), c.V2)
            }).ToList()

            ' Envolvente conservadora.
            Dim PuMax As Single = datos.Max(Function(d) d.Pu)
            Dim MSigned As Single = datos.OrderByDescending(Function(d) Math.Abs(d.M)).First().M
            Dim VuMax As Single = datos.Max(Function(d) Math.Abs(d.V))
            Dim MuAbs As Single = Math.Abs(MSigned)

            If MuAbs < 0.001F Then Continue For

            Dim estado As AnalisisSeccionV2Service.EstadoSeccion
            Try
                estado = AnalisisSeccionV2Service.CalcularEjeNeutroDadoP(
                    PuMax, TipoSeccion10.Rectangular, B, H, rec, refuerzo,
                    fc, fy, Es, 0.0F)
            Catch
                Continue For
            End Try
            If estado Is Nothing OrElse Not estado.Convergio Then Continue For

            Dim Lh As Single = Math.Max(estado.c - 0.1F * H, estado.c / 2.0F)
            Dim muSobre4Vu As Single = 0
            If VuMax > 0.001F Then muSobre4Vu = MuAbs / (4.0F * VuMax)
            Dim lvPrescr As Single = Math.Max(H, muSobre4Vu)

            ' σ por borde: usar el momento positivo máximo para σ_D y el
            ' negativo mínimo (más negativo) para σ_I. Pu es el max común.
            Dim mPos As Single = datos.Where(Function(d) d.M > 0).Select(Function(d) d.M).DefaultIfEmpty(0F).Max()
            Dim mNegAbs As Single = datos.Where(Function(d) d.M < 0).Select(Function(d) -d.M).DefaultIfEmpty(0F).Max()
            Dim sigma_D As Single = 0, sigma_I As Single = 0
            If Ag > 0 AndAlso H > 0 Then
                sigma_D = (PuMax / Ag + 6.0F * mPos / (B * H * H)) / 1000.0F
                sigma_I = (PuMax / Ag + 6.0F * mNegAbs / (B * H * H)) / 1000.0F
            End If

            lista.Add(New DetalleCombinacion With {
                .Combo = g.Key,
                .Pu = PuMax,
                .Mu = MuAbs,
                .Vu = VuMax,
                .c = estado.c,
                .Lh = Lh,
                .Lw = H,
                .MuSobre4Vu = muSobre4Vu,
                .LvPrescr = lvPrescr,
                .Sigma = Math.Max(sigma_I, sigma_D),
                .Sigma_I = sigma_I,
                .Sigma_D = sigma_D,
                .MomentoConSigno = MSigned,
                .EsGobernanteC = False,
                .EsGobernanteLV = False
            })
        Next

        If lista.Count > 0 Then
            lista.OrderByDescending(Function(d) d.c).First().EsGobernanteC = True
            lista.OrderByDescending(Function(d) d.LvPrescr).First().EsGobernanteLV = True
        End If
        Return lista
    End Function

    ' Quita el sufijo " (Max)" / " (Min)" del nombre si existe. También acepta
    ' variantes sin paréntesis ("MyCombo Max") usadas por E17.
    Public Function NombreBase(nombre As String) As String
        If String.IsNullOrEmpty(nombre) Then Return nombre
        Dim trimmed = nombre.TrimEnd()
        Dim lower = trimmed.ToLowerInvariant()
        Dim sufijos = {" (max)", " (min)", " max", " min"}
        For Each suf In sufijos
            If lower.EndsWith(suf) Then
                Return trimmed.Substring(0, trimmed.Length - suf.Length).TrimEnd()
            End If
        Next
        Return trimmed
    End Function

    Private Function AgruparPorBase(raw As List(Of DetalleCombinacion)) As List(Of DetalleCombinacion)
        Dim resultado As New List(Of DetalleCombinacion)()
        If raw Is Nothing OrElse raw.Count = 0 Then Return resultado

        Dim grupos = raw.GroupBy(Function(d) NombreBase(d.Combo))
        For Each g In grupos
            Dim instantes = g.ToList()
            ' Instante representativo: el de mayor |M3|. Captura el momento
            ' de diseño que domina para esa combinación base.
            Dim rep = instantes.OrderByDescending(Function(i) Math.Abs(i.MomentoConSigno)).First()
            ' σ por borde: máximo entre todos los instantes (así σ_I viene del
            ' Min — M3<0 — y σ_D del Max — M3>0).
            Dim sigmaIMax = instantes.Max(Function(i) i.Sigma_I)
            Dim sigmaDMax = instantes.Max(Function(i) i.Sigma_D)

            resultado.Add(New DetalleCombinacion With {
                .Combo = g.Key,
                .Pu = rep.Pu,
                .Mu = rep.Mu,
                .Vu = rep.Vu,
                .c = rep.c,
                .Lh = rep.Lh,
                .Lw = rep.Lw,
                .MuSobre4Vu = rep.MuSobre4Vu,
                .LvPrescr = rep.LvPrescr,
                .Sigma = Math.Max(sigmaIMax, sigmaDMax),
                .Sigma_I = sigmaIMax,
                .Sigma_D = sigmaDMax,
                .MomentoConSigno = rep.MomentoConSigno,
                .EsGobernanteC = False,
                .EsGobernanteLV = False
            })
        Next

        If resultado.Count > 0 Then
            resultado.OrderByDescending(Function(d) d.c).First().EsGobernanteC = True
            resultado.OrderByDescending(Function(d) d.LvPrescr).First().EsGobernanteLV = True
        End If
        Return resultado
    End Function

    ' Versión "cruda" — una entrada por combinación tal como viene guardada
    ' (con sufijos Max/Min). Útil para diagnóstico. No se usa en la auditoría.
    Public Function DetalleCombinaciones_UnLado_Raw(sec As SeccionMuro,
                                                     combosDiseno As List(Of String),
                                                     refuerzo As List(Of RefuerzoSimple),
                                                     Optional esTop As Boolean = True) As List(Of DetalleCombinacion)

        Dim lista As New List(Of DetalleCombinacion)()
        If sec Is Nothing Then Return lista
        If refuerzo Is Nothing OrElse refuerzo.Count = 0 Then Return lista
        If sec.Lista_Combinaciones Is Nothing OrElse sec.Lista_Combinaciones.Count = 0 Then Return lista

        Dim B As Single = sec.tw_Planos
        Dim H As Single = sec.Lw_Planos
        If B <= 0 OrElse H <= 0 Then Return lista

        Dim fc As Single = sec.fc
        Dim fy As Single = If(sec.fy > 0, sec.fy, 420.0F)
        Dim Es As Single = 200000.0F
        Dim rec As Single = 0.04F

        Dim combosSet As New HashSet(Of String)()
        If combosDiseno IsNot Nothing Then
            For Each c In combosDiseno : combosSet.Add(c) : Next
        End If

        For Each comb In sec.Lista_Combinaciones
            If combosSet.Count > 0 AndAlso Not combosSet.Contains(comb.Name) Then Continue For

            ' La bandera TieneFuerzasConSigno indica si la importación pobló los
            ' campos *_Top/*_Bot. Sin ella, usar .P/.M3/.V2 absolutos (legacy):
            ' ambas secciones Top y Bot ven los mismos valores (comportamiento
            ' anterior al fix de 2026-11-26). Con ella, cada sección usa sus
            ' fuerzas reales con signo.
            Dim Pu As Single
            Dim M_signed As Single
            Dim V_signed As Single
            If comb.TieneFuerzasConSigno Then
                If esTop Then
                    Pu = comb.P_Top
                    M_signed = comb.M3_Top
                    V_signed = comb.V2_Top
                Else
                    Pu = comb.P_Bot
                    M_signed = comb.M3_Bot
                    V_signed = comb.V2_Bot
                End If
            Else
                Pu = Math.Abs(comb.P)
                M_signed = comb.M3
                V_signed = comb.V2
            End If

            Dim Mu As Single = Math.Abs(M_signed)
            Dim Vu As Single = Math.Abs(V_signed)

            If Mu < 0.001F Then Continue For

            Dim estado As AnalisisSeccionV2Service.EstadoSeccion
            Try
                estado = AnalisisSeccionV2Service.CalcularEjeNeutroDadoP(
                    Pu, TipoSeccion10.Rectangular, B, H, rec, refuerzo,
                    fc, fy, Es, 0.0F)
            Catch
                Continue For
            End Try

            If estado Is Nothing OrElse Not estado.Convergio Then Continue For

            Dim Lh As Single = Math.Max(estado.c - 0.1F * H, estado.c / 2.0F)
            Dim muSobre4Vu As Single = 0
            If Vu > 0.001F Then muSobre4Vu = Mu / (4.0F * Vu)
            Dim lvPrescr As Single = Math.Max(H, muSobre4Vu)

            ' Esfuerzos [kPa] → MPa (÷1000).
            ' Convención: M3 > 0 comprime el borde Derecho (D), M3 < 0 el Izquierdo (I).
            '   σ_D = P/A + 6·M3/(tw·Lw²)   (con signo real de M3)
            '   σ_I = P/A − 6·M3/(tw·Lw²)
            ' Sigma legacy = peor caso = max(σ_I, σ_D) = σ del borde comprimido.
            Dim Ag As Single = B * H
            Dim sigma_base As Single = 0, sigma_bend As Single = 0
            Dim sigma_I As Single = 0, sigma_D As Single = 0, sigma_peor As Single = 0
            If Ag > 0 AndAlso H > 0 Then
                sigma_base = Pu / Ag                          ' kPa (Pu kN, Ag m²)
                sigma_bend = 6.0F * M_signed / (B * H * H)    ' kPa, con signo
                sigma_D = (sigma_base + sigma_bend) / 1000.0F ' MPa
                sigma_I = (sigma_base - sigma_bend) / 1000.0F
                sigma_peor = Math.Max(sigma_I, sigma_D)
            End If

            lista.Add(New DetalleCombinacion With {
                .Combo = comb.Name,
                .Pu = Pu,
                .Mu = Mu,
                .Vu = Vu,
                .c = estado.c,
                .Lh = Lh,
                .Lw = H,
                .MuSobre4Vu = muSobre4Vu,
                .LvPrescr = lvPrescr,
                .Sigma = sigma_peor,
                .Sigma_I = sigma_I,
                .Sigma_D = sigma_D,
                .MomentoConSigno = M_signed,
                .EsGobernanteC = False,
                .EsGobernanteLV = False
            })
        Next

        ' NOTA: el marcado de gobernante (c, LV) se hace en AgruparPorBase,
        ' no aquí, para que corresponda al agrupamiento por combo base.
        Return lista
    End Function

End Module
