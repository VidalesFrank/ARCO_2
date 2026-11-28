Namespace LaboratorioEB

    ''' <summary>Caso de referencia del documento docs/laboratorio-eb.md (§4).</summary>
    Public NotInheritable Class ReferenciaLabEB
        Private Sub New()
        End Sub

        Public Shared ReadOnly Desplazamientos As Double() =
            {0.0, 0.0074, 0.0294, 0.0584, 0.0888, 0.1202, 0.1523, 0.185, 0.2181, 0.2515, 0.285}

        Public Shared Function Muro() As MuroLab
            Dim m As New MuroLab With {.Nombre = "Muro de referencia (10 pisos, lw = 4.00 m)"}
            For i = 0 To 10
                m.Niveles.Add(New NivelLab With {.Nombre = If(i = 0, "Base", $"N{i}"), .Z = 3.0 * i, .Lw = 4.0, .U = Desplazamientos(i)})
            Next
            Return m
        End Function

        ''' <summary>tw 0.25, f'c 28, fy 420; bordes 3 pares #6, alma #4 @ 0.25 (dos cortinas).</summary>
        Public Shared Function Seccion() As SeccionMuroLab
            Return SeccionMuroLab.Rectangular(0.25, 4.0, 28, 420, 0.04, "#6", {0.05, 0.15, 0.25}, "#4", 0.25, 1.5)
        End Function
    End Class

    ''' <summary>Todo lo que la vista necesita de una evaluación, ya calculado.</summary>
    Public Class EvaluacionLabEB
        Public Muro As MuroLab                         ' copia con Cnom/Cdemanda asignados
        Public Metodo As ResultadoMetodoLab
        Public Normativo As ResultadoMetodoLab         ' método A, siempre
        Public Pu As Double()
        Public SeccionNom As ResultadoSeccionLab()
        Public SeccionDem As ResultadoSeccionLab()     ' Nothing donde no aplica
        Public PhiDesplazamientos As Double()          ' D, siempre que haya desplazamientos
        Public CurvaReconstruida As (Z As Double(), Phi As Double(), U As Double())
        Public LEBh As Double()                        ' NaN donde no hay requerimiento
        Public RequiereNormativo As Boolean
        Public ExtensionVerticalNormativa As Double = Double.NaN
        Public AvisoExtension As String = ""
        Public Hipotesis As New List(Of String)
    End Class

    ''' <summary>
    ''' Orquesta muro + sección + método: Cnom por nivel (con caché), Cdemanda para los
    ''' métodos de curvatura, el método A como referencia normativa y el detallado.
    ''' Sin dependencias de interfaz.
    ''' </summary>
    Public Class EvaluadorLabEB
        Public Property Muro As MuroLab
        Public Property Seccion As SeccionMuroLab
        Public Property PuBase As Double = 3000
        Public Property Modelo As ModeloConcretoDemanda = ModeloConcretoDemanda.PopovicsSinConfinar
        Public Property FormaPlastica As FormaCurvaturaPlastica = FormaCurvaturaPlastica.Triangular

        ' ── Muro real del proyecto (MuroLabFactory). Nothing → muro de referencia. ──
        ''' <summary>Sección de cada nivel (la de la base del piso de arriba); Nothing donde no hay.</summary>
        Public Property SeccionesNivel As List(Of SeccionMuroLab)
        ''' <summary>Pu por nivel (compresión +); NaN = sin dato. Nothing → PuBase·(1 − z/H).</summary>
        Public Property PuNiveles As Double()
        Public Property OrigenPu As String = ""
        ''' <summary>Mu y Vu en la base para lw ≥ Mu/4Vu de la extensión vertical (NaN = sin dato).</summary>
        Public Property MuBase As Double = Double.NaN
        Public Property VuBase As Double = Double.NaN

        Private ReadOnly _cacheNom As New Dictionary(Of Tuple(Of SeccionMuroLab, Long), ResultadoSeccionLab)

        Public Function SeccionDeNivel(i As Integer) As SeccionMuroLab
            If SeccionesNivel Is Nothing Then Return Seccion
            If i < 0 OrElse i >= SeccionesNivel.Count Then Return Nothing
            Return SeccionesNivel(i)
        End Function

        Public Sub New(muro As MuroLab, seccion As SeccionMuroLab)
            Me.Muro = muro : Me.Seccion = seccion
        End Sub

        ''' <summary>Pu(z) = Pu,base·(1 − z/H): hipótesis del caso de referencia.</summary>
        Public Function PuNivel(i As Integer) As Double
            If PuNiveles IsNot Nothing Then Return If(i < PuNiveles.Length, PuNiveles(i), Double.NaN)
            Dim H = Muro.H
            Return PuBase * (1.0 - (Muro.Niveles(i).Z - Muro.Niveles(0).Z) / H)
        End Function

        Private Function CnomCache(i As Integer, P As Double) As ResultadoSeccionLab
            Dim sec = SeccionDeNivel(i)
            If sec Is Nothing Then Return New ResultadoSeccionLab With {.Mensaje = "Sin sección en este nivel."}
            If Double.IsNaN(P) Then Return New ResultadoSeccionLab With {.Mensaje = "Sin Pu en este nivel (sin combinaciones de sismo en la dirección del muro)."}
            Dim k = Tuple.Create(sec, CLng(Math.Round(P * 100)))
            Dim r As ResultadoSeccionLab = Nothing
            If Not _cacheNom.TryGetValue(k, r) Then
                r = sec.Cnom(P, True)
                _cacheNom(k) = r
            End If
            Return r
        End Function

        Private Function Copia() As MuroLab
            Dim m As New MuroLab With {.Nombre = Muro.Nombre}
            For Each n In Muro.Niveles
                m.Niveles.Add(New NivelLab With {.Nombre = n.Nombre, .Z = n.Z, .U = n.U, .Lw = n.Lw, .Theta = n.Theta,
                                                 .NodosV = n.NodosV.ToList()})
            Next
            Return m
        End Function

        Public Function Evaluar(metodo As IMetodoEB, p As ParametrosLabEB) As EvaluacionLabEB
            Dim ev As New EvaluacionLabEB
            Dim m = Copia()
            Dim n = m.Niveles.Count
            ev.Muro = m
            ReDim ev.Pu(n - 1) : ReDim ev.SeccionNom(n - 1) : ReDim ev.SeccionDem(n - 1) : ReDim ev.LEBh(n - 1)
            If PuNiveles Is Nothing Then
                ev.Hipotesis.Add($"Pu(z) = {PuBase:F0}·(1 − z/H) kN (compresión).")
            Else
                ev.Hipotesis.Add(If(OrigenPu <> "", OrigenPu, "Pu por nivel dado."))
            End If
            ev.Hipotesis.Add($"Cdemanda con concreto '{If(Modelo = ModeloConcretoDemanda.PopovicsSinConfinar, "Popovics sin confinar", "no confinado parabólico")}'.")
            For i = 0 To n - 1
                ev.Pu(i) = PuNivel(i)
                ev.SeccionNom(i) = CnomCache(i, ev.Pu(i))
                If ev.SeccionNom(i).Convergio Then m.Niveles(i).Cnom = ev.SeccionNom(i).C
                ev.LEBh(i) = Double.NaN
            Next

            Dim mf = TryCast(metodo, MetodoF_Reconstruccion)
            If mf IsNot Nothing Then mf.Forma = FormaPlastica

            ev.Normativo = New MetodoA_NSR10().Evaluar(m, p)
            Dim res = metodo.Evaluar(m, p)

            ' Métodos de curvatura: Cdemanda con la φ de cada nivel y se evalúa otra vez.
            Dim esCurvatura = (metodo.Id = "D" OrElse metodo.Id = "E" OrElse metodo.Id = "F")
            Dim aplastado(n - 1) As Boolean
            If esCurvatura Then
                For i = 0 To n - 1
                    Dim phi = res.Niveles(i).Magnitud
                    If Double.IsNaN(phi) OrElse Math.Abs(phi) < p.CurvaturaCero Then Continue For
                    Dim secN = SeccionDeNivel(i)
                    If secN Is Nothing OrElse Double.IsNaN(ev.Pu(i)) Then Continue For
                    Dim d = secN.Cdemanda(ev.Pu(i), phi, phi > 0, Modelo)
                    ev.SeccionDem(i) = d
                    If d.Convergio Then
                        m.Niveles(i).Cdemanda = d.C
                    Else
                        aplastado(i) = True
                    End If
                Next
                res = metodo.Evaluar(m, p)
                For i = 0 To n - 1
                    If aplastado(i) Then
                        Dim rn = res.Niveles(i)
                        rn.C = Double.NaN : rn.TipoC = TipoC.Demanda
                        rn.Indice = Double.PositiveInfinity : rn.Estado = EstadoEval.Excede
                        rn.Advertencias.RemoveAll(Function(a) a.Contains("aproximado"))
                        rn.Advertencias.Add("Sin estado admisible bajo esta curvatura: " & ev.SeccionDem(i).Mensaje)
                    End If
                Next
            End If
            ev.Metodo = res

            ' Curvaturas de referencia para los diagramas (cinemática, sin C).
            If m.TieneDesplazamientos() AndAlso n >= 3 Then
                ev.PhiDesplazamientos = Cinematica.Curvaturas(m.Niveles.Select(Function(x) x.Z).ToList(),
                                                              m.Niveles.Select(Function(x) x.U).ToList(), p.Base)
            End If
            Dim fRef As New MetodoF_Reconstruccion With {.Forma = FormaPlastica}
            Dim delta = If(Double.IsNaN(p.DeltaObjetivo), m.Niveles(n - 1).U, p.DeltaObjetivo)
            If Not Double.IsNaN(delta) Then
                Dim H = m.H
                Dim Lp = If(Double.IsNaN(p.Lp), p.FactorLpLw * m.Niveles(0).Lw, p.Lp)
                Dim cb = fRef.CurvaturasBase(H, delta, p.FraccionPlastica, Lp)
                Dim fphi = fRef.Distribucion(H, Lp, cb.PhiE0, cb.PhiP0)
                Dim rec = Cinematica.ReconstruirVoladizo(fphi, H, 300, Lp)
                ev.CurvaReconstruida = (rec.Z, rec.Z.Select(Function(z) fphi(z)).ToArray(), rec.U)
            End If

            ' Detallado: normativo con el método A en la sección crítica; LEB,h con el C del método activo.
            Dim crit = ev.Normativo.Niveles(0)
            ev.RequiereNormativo = (crit.Estado = EstadoEval.Excede)
            If ev.RequiereNormativo Then
                ev.ExtensionVerticalNormativa = DetalladoEBLab.ExtensionVertical(m.Niveles(0).Lw, MuBase, VuBase, ev.AvisoExtension)
            End If
            For i = 0 To n - 1
                Dim rn = res.Niveles(i)
                If rn.Estado = EstadoEval.Excede Then
                    Dim c = If(Double.IsNaN(rn.C), m.Niveles(i).Cnom, rn.C)
                    ev.LEBh(i) = DetalladoEBLab.LongitudHorizontal(c, m.Niveles(i).Lw)
                End If
            Next
            Return ev
        End Function

        ''' <summary>Evalúa los seis métodos con los mismos parámetros (modo comparar y lectura).</summary>
        Public Function EvaluarTodos(p As ParametrosLabEB) As Dictionary(Of String, EvaluacionLabEB)
            Dim d As New Dictionary(Of String, EvaluacionLabEB)
            For Each m In CatalogoMetodosEB.Todos()
                d(m.Id) = Evaluar(m, p)
            Next
            Return d
        End Function
    End Class

    ''' <summary>
    ''' Lectura comparada para apoyar la decisión. Separa siempre lo normativo (A) de lo
    ''' comparativo/experimental y nunca propone reducir el requisito normativo.
    ''' </summary>
    Public NotInheritable Class LecturaLabEB
        Private Sub New()
        End Sub

        Public Shared Function Generar(todos As Dictionary(Of String, EvaluacionLabEB), p As ParametrosLabEB) As List(Of String)
            Dim L As New List(Of String)
            If todos Is Nothing OrElse Not todos.ContainsKey("A") Then Return L
            Dim a = todos("A")
            Dim crit = a.Normativo.Niveles(0)
            If crit.Estado = EstadoEval.NoEvaluable Then
                L.Add("NSR-10 (A): no evaluable en la sección crítica — " & String.Join(" ", crit.Advertencias))
            ElseIf a.RequiereNormativo Then
                L.Add($"NSR-10 (A): C/Clim = {crit.Indice:F2} en la base → REQUIERE elemento de borde. LEB,h ≥ {a.LEBh(0):F2} m; extensión vertical ≥ {a.ExtensionVerticalNormativa:F2} m" &
                      If(a.AvisoExtension <> "", " (" & a.AvisoExtension.TrimEnd("."c) & ")", "") & ".")
            Else
                L.Add($"NSR-10 (A): C/Clim = {crit.Indice:F2} en la base → no requiere elemento de borde por desplazamientos (verificar también el criterio de esfuerzos).")
            End If

            Dim exceden As New List(Of String), cumplen As New List(Of String), sinDatos As New List(Of String)
            For Each kv In todos
                Dim b = kv.Value.Metodo.Niveles(0)
                Select Case b.Estado
                    Case EstadoEval.Excede : exceden.Add(kv.Key)
                    Case EstadoEval.NoEvaluable : sinDatos.Add(kv.Key)
                    Case Else : cumplen.Add(kv.Key)
                End Select
            Next
            L.Add("En la base — exceden: " & If(exceden.Count = 0, "ninguno", String.Join(", ", exceden)) &
                  " · no exceden: " & If(cumplen.Count = 0, "ninguno", String.Join(", ", cumplen)) &
                  If(sinDatos.Count > 0, " · sin datos: " & String.Join(", ", sinDatos), "") & ".")

            For Each id In {"F", "D"}
                If Not todos.ContainsKey(id) Then Continue For
                Dim ev = todos(id)
                Dim b = ev.Metodo.Niveles(0)
                If b.Estado = EstadoEval.NoEvaluable Then Continue For
                Dim eps = If(ev.SeccionDem(0) IsNot Nothing AndAlso ev.SeccionDem(0).Convergio, ev.SeccionDem(0).EpsConcreto, Double.NaN)
                Dim txt = $"{id} ({ev.Metodo.Nombre.ToLower()}): índice base {DibujoLab.F(b.Indice, 2)}"
                If Not Double.IsNaN(eps) Then txt &= $", εc = {eps * 1000:F2}‰ vs εlim = {p.EpsLim * 1000:F1}‰"
                If Double.IsPositiveInfinity(b.Indice) Then txt &= " — sin estado admisible (aplastamiento con el modelo de concreto elegido)"
                If id = "F" AndAlso Not Double.IsNaN(crit.Indice) AndAlso Not Double.IsNaN(b.Indice) Then
                    txt &= If(b.Indice > crit.Indice, " — más exigente que la norma", " — menos exigente que la norma")
                    txt &= $" con fracción plástica {p.FraccionPlastica:F2} y Lp/lw {p.FactorLpLw:F2} (hipótesis a calibrar)"
                End If
                If id = "D" Then txt &= " — con desplazamientos elásticos no aparece la concentración plástica"
                L.Add(txt & ".")
            Next

            ' Altura hasta donde algún método no normativo marca exceso
            Dim zMax = Double.NaN, quien = ""
            For Each kv In todos
                If kv.Key = "A" Then Continue For
                For Each rn In kv.Value.Metodo.Niveles
                    If rn.Estado = EstadoEval.Excede AndAlso (Double.IsNaN(zMax) OrElse rn.Z > zMax) Then zMax = rn.Z : quien = kv.Key
                Next
            Next
            If Not Double.IsNaN(zMax) Then
                Dim ext = a.ExtensionVerticalNormativa
                Dim txt = $"El exceso no normativo más alto está en z = {zMax:F2} m (método {quien})"
                If a.RequiereNormativo AndAlso Not Double.IsNaN(ext) Then
                    txt &= If(zMax > ext, $": por ENCIMA de la extensión normativa ({ext:F2} m) — revisar.", $": dentro de la extensión normativa ({ext:F2} m).")
                Else
                    txt &= "."
                End If
                L.Add(txt)
            End If
            L.Add("Los métodos B a F son de estudio: no reducen ni sustituyen el requisito normativo.")
            Return L
        End Function
    End Class

End Namespace
