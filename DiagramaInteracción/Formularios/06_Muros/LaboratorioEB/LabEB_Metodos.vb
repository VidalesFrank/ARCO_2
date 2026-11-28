Namespace LaboratorioEB

    ' Convención de ubicación: cada NivelLab es la sección en esa cota, es decir,
    ' la base del entrepiso de arriba. Las magnitudes de ENTREPISO (deriva,
    ' curvatura promedio por rotaciones) se reportan en la sección de la base
    ' de su entrepiso, que es la crítica del tramo. La cubierta no tiene
    ' entrepiso encima: queda "no evaluable" en esos métodos.

    ''' <summary>Base de los métodos: arma el resultado y su encabezado.</summary>
    Public MustInherit Class MetodoEBBase
        Implements IMetodoEB
        Public MustOverride ReadOnly Property Id As String Implements IMetodoEB.Id
        Public MustOverride ReadOnly Property Nombre As String Implements IMetodoEB.Nombre
        Public MustOverride ReadOnly Property Clase As ClaseMetodo Implements IMetodoEB.Clase
        Public MustOverride Function Evaluar(muro As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab Implements IMetodoEB.Evaluar

        Protected Function NuevoResultado() As ResultadoMetodoLab
            Return New ResultadoMetodoLab With {.Id = Id, .Nombre = Nombre, .Clase = Clase}
        End Function

        Protected Shared Function NivelBase(n As NivelLab) As ResultadoNivelLab
            Return New ResultadoNivelLab With {.Nivel = n.Nombre, .Z = n.Z}
        End Function

        ''' <summary>Desplazamiento de diseño: el objetivo si se dio, si no el de la cubierta.</summary>
        Protected Shared Function DeltaDiseno(m As MuroLab, p As ParametrosLabEB) As Double
            If Not Double.IsNaN(p.DeltaObjetivo) Then Return p.DeltaObjetivo
            Return m.Niveles(m.Niveles.Count - 1).U
        End Function

        ''' <summary>Falla temprana común: datos inválidos → todos los niveles grises con el motivo.</summary>
        Protected Function SinDatos(m As MuroLab, r As ResultadoMetodoLab, motivo As String) As ResultadoMetodoLab
            r.Advertencias.Add(motivo)
            For Each n In m.Niveles
                Dim rn = NivelBase(n) : rn.Advertencias.Add(motivo) : r.Niveles.Add(rn)
            Next
            Return r
        End Function

        ''' <summary>C para métodos de curvatura: el de demanda si existe; si no, el nominal marcado como aproximado.</summary>
        Protected Shared Sub AsignarCCurvatura(rn As ResultadoNivelLab, n As NivelLab)
            If Not Double.IsNaN(n.Cdemanda) Then
                rn.C = n.Cdemanda : rn.TipoC = TipoC.Demanda
            ElseIf Not Double.IsNaN(n.Cnom) Then
                rn.C = n.Cnom : rn.TipoC = TipoC.Nominal
                rn.Advertencias.Add("Indicador aproximado: se usa C nominal contra un Clim de curvatura (no es una verificación mecánica).")
            End If
        End Sub
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>A — NSR-10 C.21.9.6.2: Clim = lw/[600·max(δu/hw, mín)], comprobación en la sección crítica.</summary>
    Public Class MetodoA_NSR10
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "A"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "NSR-10 — desplazamiento global"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Normativo
            End Get
        End Property

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            r.Referencia = "NSR-10 C.21.9.6.2"
            r.Hipotesis.Add("Muro continuo de la base a la cubierta, con una sola sección crítica a flexo-compresión (la base).")
            r.Hipotesis.Add("C = profundidad del eje neutro para Pu mayorada y resistencia nominal (Cnom).")
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            Dim du = DeltaDiseno(m, p)
            If Double.IsNaN(du) Then Return SinDatos(m, r, "Falta δu (desplazamiento de diseño).")
            Dim H = m.H
            Dim rel = Math.Abs(du) / H
            r.Parametros("δu") = du : r.Parametros("hw") = H : r.Parametros("δu/hw") = rel
            r.Parametros("mín δu/hw") = p.DerivaMinima
            Dim lwBase = m.Niveles(0).Lw
            If H / lwBase < 2.0 Then
                r.Advertencias.Add($"hw/lw = {H / lwBase:F2} < 2: muro poco esbelto; verificar en NSR-10 si aplica el método por desplazamientos (ACI 318-14 lo restringe a hw/lw ≥ 2).")
            End If
            For i = 0 To m.Niveles.Count - 1
                Dim n = m.Niveles(i)
                Dim rn = NivelBase(n)
                rn.NombreMagnitud = "δu/hw" : rn.Magnitud = rel
                rn.Clim = ReglasLab.ClimPorRelacion(n.Lw, rel, p.DerivaMinima)
                rn.Intermedios("lw") = n.Lw
                rn.Ecuacion = $"Clim = {n.Lw:F3} / [600 × max({rel:F5}, {p.DerivaMinima:F4})] = {rn.Clim:F4} m"
                If Not Double.IsNaN(n.Cnom) Then rn.C = n.Cnom : rn.TipoC = TipoC.Nominal
                rn.EsSeccionCritica = (i = 0)
                If i > 0 Then rn.Advertencias.Add("Extensión comparativa: la comprobación normativa es solo en la sección crítica (base).")
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>B — Altura restante: ri = |uH − ui|/(H − zi). Aproximación comparativa, no exigencia de la NSR-10.</summary>
    Public Class MetodoB_AlturaRestante
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "B"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "Desplazamiento relativo hasta la cubierta"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Comparativo
            End Get
        End Property

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            r.Referencia = "Aproximación comparativa adaptada a NSR-10 (no es reproducción certificada de software comercial)"
            r.Hipotesis.Add("Cada sección se trata como la base de un voladizo con la altura restante hasta la cubierta.")
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            If Not m.TieneDesplazamientos() Then Return SinDatos(m, r, "Faltan desplazamientos por nivel.")
            Dim top = m.Niveles(m.Niveles.Count - 1)
            For i = 0 To m.Niveles.Count - 1
                Dim n = m.Niveles(i)
                Dim rn = NivelBase(n)
                Dim hRest = top.Z - n.Z
                If hRest <= 0 Then
                    rn.Advertencias.Add("Cubierta: sin altura restante (división por cero).")
                Else
                    Dim dRel = top.U - n.U
                    Dim ri = Math.Abs(dRel) / hRest
                    rn.NombreMagnitud = "r" : rn.Magnitud = ri
                    rn.Intermedios("δrel") = dRel : rn.Intermedios("Hrestante") = hRest
                    If dRel * top.U < 0 Then rn.Advertencias.Add("El desplazamiento relativo tiene signo contrario al de la cubierta.")
                    rn.Clim = ReglasLab.ClimPorRelacion(n.Lw, ri, p.DerivaMinima)
                    rn.Ecuacion = $"r = |{top.U:F4} − {n.U:F4}| / {hRest:F2} = {ri:F5};  Clim = {n.Lw:F3}/[600·max(r, {p.DerivaMinima:F4})] = {rn.Clim:F4} m"
                    If Not Double.IsNaN(n.Cnom) Then rn.C = n.Cnom : rn.TipoC = TipoC.Nominal
                End If
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>C — Deriva de entrepiso. Solo investigación.</summary>
    Public Class MetodoC_Deriva
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "C"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "Deriva de entrepiso (investigación)"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Investigacion
            End Get
        End Property

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            r.Advertencias.Add("La deriva incluye la rotación acumulada de los niveles inferiores y la deformación por cortante: no representa la demanda local de curvatura. No es una alternativa normativa.")
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            If Not m.TieneDesplazamientos() Then Return SinDatos(m, r, "Faltan desplazamientos por nivel.")
            Dim z = m.Niveles.Select(Function(n) n.Z).ToList(), u = m.Niveles.Select(Function(n) n.U).ToList()
            Dim g = Cinematica.Derivas(z, u)
            For i = 0 To m.Niveles.Count - 1
                Dim n = m.Niveles(i)
                Dim rn = NivelBase(n)
                If i = m.Niveles.Count - 1 Then
                    rn.Advertencias.Add("Cubierta: no hay entrepiso encima.")
                Else
                    Dim gi = g(i + 1)
                    rn.NombreMagnitud = "γ" : rn.Magnitud = gi
                    rn.Clim = ReglasLab.ClimPorRelacion(n.Lw, gi, p.DerivaMinima)
                    rn.Ecuacion = $"γ = ({u(i + 1):F4} − {u(i):F4}) / {z(i + 1) - z(i):F2} = {gi:F5};  Clim = {rn.Clim:F4} m"
                    If Not Double.IsNaN(n.Cnom) Then rn.C = n.Cnom : rn.TipoC = TipoC.Nominal
                End If
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>D — Curvatura por diferencias finitas de los desplazamientos; Clim,φ = εlim/|φ|.</summary>
    Public Class MetodoD_CurvaturaDesplazamientos
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "D"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "Curvatura por desplazamientos"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Investigacion
            End Get
        End Property

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            r.Hipotesis.Add($"εc,lim = {p.EpsLim} (referencia editable, no criterio universal de falla).")
            r.Hipotesis.Add("La segunda diferencia de u incluye deformación por cortante y rotación de la base si el modelo las tiene.")
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            If Not m.TieneDesplazamientos() Then Return SinDatos(m, r, "Faltan desplazamientos por nivel.")
            If m.Niveles.Count < 3 Then Return SinDatos(m, r, "Se necesitan al menos tres niveles para una segunda diferencia.")
            Select Case p.Base
                Case TratamientoBase.Empotrado : r.Hipotesis.Add("Base: empotramiento perfecto, θ(0) = 0 → φ0 = 2(u1 − u0)/h1².")
                Case TratamientoBase.Extrapolado : r.Hipotesis.Add("Base: extrapolación lineal de φ1 y φ2.")
            End Select
            Dim z = m.Niveles.Select(Function(n) n.Z).ToList(), u = m.Niveles.Select(Function(n) n.U).ToList()
            Dim phi = Cinematica.Curvaturas(z, u, p.Base)
            For i = 0 To m.Niveles.Count - 1
                Dim n = m.Niveles(i)
                Dim rn = NivelBase(n)
                rn.NombreMagnitud = "φ" : rn.Magnitud = phi(i)
                If Double.IsNaN(phi(i)) Then
                    rn.Advertencias.Add(If(i = 0, "Base sin tratamiento de borde.", "Cubierta: no hay nivel superior para la diferencia central."))
                Else
                    rn.Clim = ReglasLab.ClimPorCurvatura(p.EpsLim, phi(i), p.CurvaturaCero)
                    rn.Ecuacion = If(Double.IsPositiveInfinity(rn.Clim),
                                     $"φ = {phi(i):E3} ≈ 0 → Clim = ∞ (no gobierna)",
                                     $"φ = {phi(i):E4} 1/m;  Clim,φ = {p.EpsLim} / |φ| = {rn.Clim:F4} m")
                    AsignarCCurvatura(rn, n)
                End If
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>E — Curvatura promedio de entrepiso por rotaciones seccionales: φ = (θi+1 − θi)/h.</summary>
    Public Class MetodoE_CurvaturaRotaciones
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "E"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "Curvatura por rotaciones seccionales"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Investigacion
            End Get
        End Property

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            r.Hipotesis.Add("Curvatura PROMEDIO del entrepiso, no la máxima localizada.")
            r.Hipotesis.Add("θ por regresión v = a + b·x sobre los nodos de la sección (coordenadas locales); θ dada si no hay nodos.")
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            Dim n = m.Niveles.Count
            Dim th(n - 1) As Double, r2(n - 1) As Double
            For i = 0 To n - 1
                Dim reg = Cinematica.RotacionPorRegresion(m.Niveles(i).NodosV)
                th(i) = If(Double.IsNaN(reg.Theta), m.Niveles(i).Theta, reg.Theta)
                r2(i) = reg.R2
            Next
            For i = 0 To n - 1
                Dim nv = m.Niveles(i)
                Dim rn = NivelBase(nv)
                rn.Intermedios("θ") = th(i)
                If Not Double.IsNaN(r2(i)) Then
                    rn.Intermedios("R²") = r2(i)
                    If r2(i) < p.R2Minimo Then rn.Advertencias.Add($"R² = {r2(i):F3}: la hipótesis de secciones planas no es representativa en este nivel.")
                End If
                If i = n - 1 Then
                    rn.Advertencias.Add("Cubierta: no hay entrepiso encima.")
                ElseIf Double.IsNaN(th(i)) OrElse Double.IsNaN(th(i + 1)) Then
                    rn.Advertencias.Add("Faltan rotaciones (nodos o θ) en este nivel o en el siguiente.")
                Else
                    Dim h = m.Niveles(i + 1).Z - nv.Z
                    Dim phi = (th(i + 1) - th(i)) / h
                    rn.NombreMagnitud = "φ prom" : rn.Magnitud = phi
                    rn.Clim = ReglasLab.ClimPorCurvatura(p.EpsLim, phi, p.CurvaturaCero)
                    rn.Ecuacion = $"φprom = ({th(i + 1):E4} − {th(i):E4}) / {h:F2} = {phi:E4} 1/m;  Clim,φ = {rn.Clim:F4} m"
                    AsignarCCurvatura(rn, nv)
                End If
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    Public Enum FormaCurvaturaPlastica
        Triangular     ' φp(z) = φp0·max(1 − z/Lp, 0)
        Uniforme       ' φp(z) = φp0 en z ≤ Lp (rótula concentrada clásica)
    End Enum

    ''' <summary>
    ''' F — Reconstrucción paramétrica φ(z) = φe(z) + φp(z) compatible con un desplazamiento objetivo.
    ''' La fracción plástica y Lp son hipótesis que requieren calibración.
    ''' </summary>
    Public Class MetodoF_Reconstruccion
        Inherits MetodoEBBase
        Public Overrides ReadOnly Property Id As String
            Get
                Return "F"
            End Get
        End Property
        Public Overrides ReadOnly Property Nombre As String
            Get
                Return "Reconstrucción elástica + plástica"
            End Get
        End Property
        Public Overrides ReadOnly Property Clase As ClaseMetodo
            Get
                Return ClaseMetodo.Investigacion
            End Get
        End Property
        Public Property Forma As FormaCurvaturaPlastica = FormaCurvaturaPlastica.Triangular

        ''' <summary>Curvaturas en la base para H, δ, fracción plástica y Lp dados.</summary>
        Public Function CurvaturasBase(H As Double, delta As Double, fraccionPlastica As Double, Lp As Double) As (PhiE0 As Double, PhiP0 As Double)
            Dim dp = fraccionPlastica * delta, de = delta - dp
            Dim phiE0 = 3.0 * de / (H * H)
            Dim lpE = Math.Min(Lp, H)
            Dim fp = If(Forma = FormaCurvaturaPlastica.Triangular, H * lpE / 2.0 - lpE * lpE / 6.0, H * lpE - lpE * lpE / 2.0)
            Return (phiE0, If(fp > 0, dp / fp, 0.0))
        End Function

        Public Function Distribucion(H As Double, Lp As Double, phiE0 As Double, phiP0 As Double) As Func(Of Double, Double)
            Dim forma = Me.Forma
            Return Function(zz As Double)
                       Dim pe = phiE0 * (1.0 - zz / H)
                       Dim pp As Double
                       If forma = FormaCurvaturaPlastica.Triangular Then
                           pp = phiP0 * Math.Max(1.0 - zz / Lp, 0.0)
                       Else
                           pp = If(zz <= Lp, phiP0, 0.0)
                       End If
                       Return pe + pp
                   End Function
        End Function

        Public Overrides Function Evaluar(m As MuroLab, p As ParametrosLabEB) As ResultadoMetodoLab
            Dim r = NuevoResultado()
            Dim err = m.Validar()
            If err.Count > 0 Then Return SinDatos(m, r, String.Join(" ", err))
            Dim H = m.H
            Dim delta = DeltaDiseno(m, p)
            If Double.IsNaN(delta) Then Return SinDatos(m, r, "Falta el desplazamiento objetivo.")
            Dim Lp = If(Double.IsNaN(p.Lp), p.FactorLpLw * m.Niveles(0).Lw, p.Lp)
            Dim cb = CurvaturasBase(H, delta, p.FraccionPlastica, Lp)
            Dim phiF = Distribucion(H, Lp, cb.PhiE0, cb.PhiP0)
            Dim rec = Cinematica.ReconstruirVoladizo(phiF, H, p.SegmentosIntegracion, Lp)
            Dim uTop = rec.U(rec.U.Length - 1)
            r.Parametros("δ objetivo") = delta : r.Parametros("Lp") = Lp
            r.Parametros("fracción plástica") = p.FraccionPlastica
            r.Parametros("φe0") = cb.PhiE0 : r.Parametros("φp0") = cb.PhiP0
            r.Parametros("u cubierta reconstruido") = uTop
            r.Hipotesis.Add($"φe lineal (máx. en la base); φp {If(Forma = FormaCurvaturaPlastica.Triangular, "triangular", "uniforme")} en Lp = {Lp:F2} m.")
            r.Hipotesis.Add("Participación plástica y Lp: hipótesis editables, requieren calibración (no son universales).")
            Dim errRel = If(delta <> 0, Math.Abs(uTop - delta) / Math.Abs(delta), Math.Abs(uTop))
            r.Parametros("error reconstrucción") = errRel
            If errRel > p.TolReconstruccion Then r.Advertencias.Add($"La deformada reconstruida no alcanza el objetivo: error relativo {errRel:E2}.")
            For Each n In m.Niveles
                Dim rn = NivelBase(n)
                Dim zr = n.Z - m.Niveles(0).Z
                Dim phi = phiF(zr)
                rn.NombreMagnitud = "φ" : rn.Magnitud = phi
                rn.Intermedios("u reconstruido") = Cinematica.Interpolar(rec.Z, rec.U, zr)
                rn.Intermedios("θ reconstruido") = Cinematica.Interpolar(rec.Z, rec.Theta, zr)
                rn.Clim = ReglasLab.ClimPorCurvatura(p.EpsLim, phi, p.CurvaturaCero)
                rn.Ecuacion = If(Double.IsPositiveInfinity(rn.Clim), "φ ≈ 0 → Clim = ∞ (no gobierna)",
                                 $"φ(z = {zr:F2}) = {phi:E4} 1/m;  Clim,φ = {p.EpsLim} / φ = {rn.Clim:F4} m")
                AsignarCCurvatura(rn, n)
                ReglasLab.Calificar(rn, p.UmbralAlerta)
                r.Niveles.Add(rn)
            Next
            Return r
        End Function
    End Class

    ' ────────────────────────────────────────────────────────────────────────
    ''' <summary>G — Deformaciones de fibras extremas en una sección plana: ε(x) = ε0 + φ·x (compresión +).</summary>
    Public Class EstadoFibras
        Public EpsIzq As Double, EpsDer As Double
        Public EpsCompresion As Double     ' máxima compresión (≥ 0; 0 si no hay)
        Public EpsTraccion As Double       ' máxima tracción como magnitud (≥ 0)
        Public C As Double                 ' desde la fibra más comprimida; +∞ si toda comprimida, 0 si toda traccionada
        Public BordeComprimido As String = ""
        Public Caso As String = ""
        Public IDeps As Double             ' εcompresión / εlim

        ''' <summary>x se mide desde el centroide, positivo hacia el borde derecho.</summary>
        Public Shared Function Evaluar(eps0 As Double, phi As Double, lw As Double, epsLim As Double,
                                       Optional phiCero As Double = 0.0000001) As EstadoFibras
            Dim e As New EstadoFibras
            e.EpsIzq = eps0 - phi * lw / 2.0
            e.EpsDer = eps0 + phi * lw / 2.0
            Dim emax = Math.Max(e.EpsIzq, e.EpsDer), emin = Math.Min(e.EpsIzq, e.EpsDer)
            e.EpsCompresion = Math.Max(emax, 0.0)
            e.EpsTraccion = Math.Max(-emin, 0.0)
            e.BordeComprimido = If(emax <= 0, "—", If(e.EpsDer >= e.EpsIzq, "Derecho", "Izquierdo"))
            If Math.Abs(phi) < phiCero Then
                e.C = If(eps0 > 0, Double.PositiveInfinity, If(eps0 < 0, 0.0, Double.NaN))
                e.Caso = If(eps0 > 0, "Curvatura nula, compresión uniforme", If(eps0 < 0, "Curvatura nula, tracción uniforme", "Sin deformación"))
            ElseIf emin >= 0 Then
                e.C = emax / Math.Abs(phi)
                e.Caso = "Compresión completa: eje neutro fuera de la sección"
            ElseIf emax <= 0 Then
                e.C = 0.0
                e.Caso = "Tracción completa: no hay bloque comprimido"
            Else
                e.C = emax / Math.Abs(phi)
                e.Caso = "Flexión: eje neutro dentro de la sección"
            End If
            e.IDeps = e.EpsCompresion / epsLim
            Return e
        End Function
    End Class

    ''' <summary>Catálogo de métodos disponibles en el laboratorio.</summary>
    Public NotInheritable Class CatalogoMetodosEB
        Private Sub New()
        End Sub
        Public Shared Function Todos() As List(Of IMetodoEB)
            Return New List(Of IMetodoEB) From {
                New MetodoA_NSR10(), New MetodoB_AlturaRestante(), New MetodoC_Deriva(),
                New MetodoD_CurvaturaDesplazamientos(), New MetodoE_CurvaturaRotaciones(), New MetodoF_Reconstruccion()}
        End Function
    End Class

End Namespace
