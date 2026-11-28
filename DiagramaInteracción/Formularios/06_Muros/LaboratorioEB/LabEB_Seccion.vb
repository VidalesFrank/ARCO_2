Namespace LaboratorioEB

    Public Enum ModeloConcretoDemanda
        ''' <summary>Parábola + rama descendente hasta 0 en ε = 0.003 (en toda la sección).</summary>
        NoConfinadoParabolico
        ''' <summary>Popovics/Mander con f'cc = f'c, εc0 = 0.002 (sin confinamiento, sin descascaramiento).</summary>
        PopovicsSinConfinar
    End Enum

    Public Class ResultadoSeccionLab
        Public C As Double = Double.NaN          ' m, desde la fibra comprimida
        Public Tipo As TipoC = TipoC.NoDisponible
        Public M As Double = Double.NaN          ' kN·m (Mn si nominal; M bajo la curvatura si demanda)
        Public EpsConcreto As Double = Double.NaN
        Public EpsAceroTraccion As Double = Double.NaN
        Public Convergio As Boolean
        Public Mensaje As String = ""
    End Class

    ''' <summary>
    ''' Sección rectangular de muro para el laboratorio. Ejes: Y a lo largo de lw
    ''' desde el centroide (Y &gt; 0 = borde derecho), X a lo ancho de tw.
    ''' Reutiliza los motores existentes: Whitney (Cnom) y fibras (Cdemanda).
    ''' </summary>
    Public Class SeccionMuroLab
        Public Const EPS_CU_NO_CONFINADO As Double = 0.003
        Public Tw As Double, Lw As Double, Rec As Double = 0.04
        Public Fc As Double, Fy As Double = 420, Es As Double = 200000
        Public Barras As New List(Of RefuerzoSimple)

        ''' <summary>Barras reflejadas en Y si se comprime el borde izquierdo (los motores comprimen Y+).</summary>
        Private Function BarrasPara(bordeDerechoComprimido As Boolean) As List(Of RefuerzoSimple)
            If bordeDerechoComprimido Then Return Barras
            Return Barras.Select(Function(b) New RefuerzoSimple(b.Id_Patron, b.Name_Barra, b.Db, b.Asb, b.Coordenada_X, -b.Coordenada_Y) With {.Fy = b.Fy}).ToList()
        End Function

        ''' <summary>
        ''' Cnom: c para Pu mayorada y resistencia nominal (bloque de Whitney, εcu = 0.003),
        ''' con AnalisisSeccionV2Service.CalcularEjeNeutroDadoP. Pu: compresión +.
        ''' </summary>
        Public Function Cnom(Pu As Double, bordeDerechoComprimido As Boolean) As ResultadoSeccionLab
            Dim r As New ResultadoSeccionLab With {.Tipo = TipoC.Nominal}
            Dim e = AnalisisSeccionV2Service.CalcularEjeNeutroDadoP(CSng(Pu), Funciones_10_AnalisisSeccion.TipoSeccion10.Rectangular,
                                                                    CSng(Tw), CSng(Lw), CSng(Rec), BarrasPara(bordeDerechoComprimido),
                                                                    CSng(Fc), CSng(Fy), CSng(Es))
            r.Convergio = e.Convergio : r.Mensaje = e.Mensaje
            If e.Convergio Then
                r.C = e.c : r.M = e.Mn : r.EpsConcreto = 0.003 : r.EpsAceroTraccion = e.Es_extrema_tracc
            End If
            Return r
        End Function

        ''' <summary>
        ''' Cdemanda: c que equilibra P bajo la curvatura demandada φ (fibras).
        ''' εc = φ·c es la deformación de compresión extrema bajo esa demanda.
        ''' </summary>
        Public Function Cdemanda(P As Double, phi As Double, bordeDerechoComprimido As Boolean,
                                 Optional modelo As ModeloConcretoDemanda = ModeloConcretoDemanda.PopovicsSinConfinar) As ResultadoSeccionLab
            Dim r As New ResultadoSeccionLab With {.Tipo = TipoC.Demanda}
            If Math.Abs(phi) < 0.0000001 Then
                r.Mensaje = "Curvatura nula: el eje neutro no está definido."
                Return r
            End If
            Dim recFib As Single, fcc As Single, epsCC As Single
            If modelo = ModeloConcretoDemanda.NoConfinadoParabolico Then
                recFib = CSng(Tw / 2.0)            ' núcleo de ancho 0: todo con la curva no confinada
                fcc = CSng(Fc) : epsCC = 0.002F
            Else
                recFib = 0.0001F                   ' todo "núcleo", con f'cc = f'c: Popovics sin confinar
                fcc = CSng(Fc) : epsCC = 0.002F
            End If
            Dim M As Single, ecc As Single, ems As Single, ok As Boolean
            Dim c = Funciones_10_AnalisisSeccion.EjeNeutroBajoCurvatura10(CSng(Tw), CSng(Lw), recFib, BarrasPara(bordeDerechoComprimido),
                                                                         CSng(Fc), CSng(Fy), CSng(Es), fcc, epsCC, 0.005F,
                                                                         CSng(P), CSng(Math.Abs(phi)), M, ecc, ems, ok)
            r.Convergio = ok
            r.C = c : r.M = M : r.EpsConcreto = Math.Abs(phi) * c : r.EpsAceroTraccion = ems
            r.Mensaje = If(ok, "OK", "Sin equilibrio para esta curvatura (el concreto ya no toma la carga axial con este modelo).")
            If ok AndAlso r.EpsConcreto > EPS_CU_NO_CONFINADO Then
                If modelo = ModeloConcretoDemanda.NoConfinadoParabolico Then
                    ' El "equilibrio" que queda es espurio: la fibra extrema ya se aplastó.
                    r.Convergio = False
                    r.Mensaje = $"εc = {r.EpsConcreto:F4} > {EPS_CU_NO_CONFINADO}: el concreto no confinado ya se aplastó; no hay estado admisible."
                Else
                    r.Mensaje = $"εc = {r.EpsConcreto:F4} > {EPS_CU_NO_CONFINADO}: Popovics sin descascaramiento sobrestima la capacidad más allá de este punto."
                End If
            End If
            Return r
        End Function

        ''' <summary>Fábrica: muro rectangular con barras concentradas en los bordes y malla de dos cortinas en el alma.</summary>
        Public Shared Function Rectangular(tw As Double, lw As Double, fc As Double, fy As Double, rec As Double,
                                           barraBorde As String, posicionesBorde As Double(), barraAlma As String,
                                           sepAlma As Double, yAlmaMax As Double) As SeccionMuroLab
            Dim s As New SeccionMuroLab With {.Tw = tw, .Lw = lw, .Fc = fc, .Fy = fy, .Rec = rec}
            Dim xC = tw / 2.0 - rec
            Dim id = 0
            Dim aB = Funciones_00_Varias.AreaRefuerzo(barraBorde), dB = Funciones_00_Varias.DiametroRefuerzo(barraBorde)
            For Each d In posicionesBorde              ' distancia desde el borde
                For Each signo In {-1.0, 1.0}
                    For Each x In {-xC, xC}
                        s.Barras.Add(New RefuerzoSimple(id, barraBorde, CSng(dB), CSng(aB), CSng(x), CSng(signo * (lw / 2.0 - d)))) : id += 1
                    Next
                Next
            Next
            If sepAlma > 0 Then
                Dim aA = Funciones_00_Varias.AreaRefuerzo(barraAlma), dA = Funciones_00_Varias.DiametroRefuerzo(barraAlma)
                Dim nA = CInt(Math.Floor(2 * yAlmaMax / sepAlma + 0.000001))
                For k = 0 To nA
                    Dim y = -yAlmaMax + k * sepAlma
                    For Each x In {-xC, xC}
                        s.Barras.Add(New RefuerzoSimple(id, barraAlma, CSng(dA), CSng(aA), CSng(x), CSng(y))) : id += 1
                    Next
                Next
            End If
            Return s
        End Function
    End Class

End Namespace
