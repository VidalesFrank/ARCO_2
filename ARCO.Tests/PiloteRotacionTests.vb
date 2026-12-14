Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.IO
Imports System.Linq
Imports System.Runtime.Serialization.Formatters.Binary
Imports ARCO

''' <summary>
''' Rotación del dado, orientación de la columna y posición de la columna
''' dentro del dado (2026-12-14).
'''   · Dado.AnguloPlanta   giro del dado (los momentos de ETABS se proyectan a sus ejes)
'''   · Dado.AnguloColumna  orientación real de la columna (punzonamiento y ancho de puntal)
'''   · TipoDado.ColumnaX/Y punto de inserción: la carga entra ahí → P·e respecto
'''                         al centroide de pilotes
''' </summary>
<TestClass>
Public Class PiloteRotacionTests

    Private Shared Function Contenedor(pilotes As IEnumerable(Of Double()),
                                       Optional ancho As Double = 3.0,
                                       Optional largo As Double = 3.0) As cPilotes
        Dim c As New cPilotes()
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15, .Qc_Admisible = 2000, .Qt_Admisible = 500,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"
        })
        Dim td As New TipoDado With {
            .Nombre = "D1", .Espesor = 0.8, .Recubrimiento = 0.075,
            .Fc = 21, .Fy = 420, .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4, .Beta_Puntal = 0.75
        }
        For Each p In pilotes
            td.Pilotes.Add(New PilotePosicion(p(0), p(1), "PP60"))
        Next
        td.Poligono = PiloteService.GenerarPoligonoRectangular(ancho, largo)
        c.TiposDado.Add(td)
        Dim d As New Dado With {.JointLabel = "J1", .NombreTipoDado = "D1"}
        c.Dados.Add(d)
        Return c
    End Function

    Private Shared Function Combo(fz As Double, mx As Double, my As Double) As CombinacionDado
        Return New CombinacionDado With {.LoadCase = "U1", .FZ = fz, .MX = mx, .MY = my}
    End Function

    ' ─── Reparto a pilotes ──────────────────────────────────────────

    <TestMethod>
    Public Sub DadoSimetrico_Girado90_MismasFuerzasExtremas()
        Dim c = Contenedor({New Double() {-0.9, -0.9}, New Double() {0.9, -0.9},
                            New Double() {-0.9, 0.9}, New Double() {0.9, 0.9}})
        Dim td = c.TiposDado(0), d = c.Dados(0)
        Dim cmb = Combo(4000, 300, 120)
        Dim f0 = PiloteService.FuerzasPilotesCombinacion(d, td, cmb)
        d.AnguloPlanta = 90
        Dim f90 = PiloteService.FuerzasPilotesCombinacion(d, td, cmb)
        Assert.AreEqual(f0.Max(), f90.Max(), 1.0E-6, "Un dado de 4 pilotes simétrico girado 90° tiene el mismo pilote crítico.")
        Assert.AreEqual(f0.Min(), f90.Min(), 1.0E-6)
        Assert.AreEqual(4000, f90.Sum(), 1.0E-6, "Equilibrio vertical.")
    End Sub

    <TestMethod>
    Public Sub DadoDosPilotes_ElGiroCambiaQueMomentoReparte()
        ' Dos pilotes sobre el eje x' local: solo el momento que genera
        ' gradiente en x' (M_y local) los separa.
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}}, 3.0, 1.0)
        Dim td = c.TiposDado(0), d = c.Dados(0)
        Dim cmb = Combo(1000, 100, 0)        ' solo MX global

        Dim f0 = PiloteService.FuerzasPilotesCombinacion(d, td, cmb)
        Assert.AreEqual(500, f0(0), 1.0E-6, "Con θ = 0, MX global no carga la línea de pilotes en x'.")
        Assert.AreEqual(500, f0(1), 1.0E-6)

        d.AnguloPlanta = 90                   ' ahora MX global cae sobre x' del dado
        Dim f90 = PiloteService.FuerzasPilotesCombinacion(d, td, cmb)
        Assert.AreEqual(100, Math.Abs(f90(1) - f90(0)), 1.0E-6,
                        "Con θ = 90°, el par 100 kN·m sobre brazo 2 m da ±50 kN.")
        Assert.AreEqual(1000, f90.Sum(), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub ColumnaExcentrica_AgregaPe_YConservaEquilibrio()
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}}, 3.0, 1.0)
        Dim td = c.TiposDado(0), d = c.Dados(0)
        td.ColumnaX = 0.5
        Dim f = PiloteService.FuerzasPilotesCombinacion(d, td, Combo(1000, 0, 0))
        ' P en x = 0.5: el pilote de +1 toma 750 y el de −1, 250.
        Assert.AreEqual(250, f(0), 1.0E-6)
        Assert.AreEqual(750, f(1), 1.0E-6)
        ' Momento de las reacciones respecto a la columna = 0 (no hay M aplicado).
        Dim mCol = f(0) * (-1.0 - 0.5) + f(1) * (1.0 - 0.5)
        Assert.AreEqual(0, mCol, 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub ColumnaCentrada_IgualQueAntes()
        ' Compatibilidad: columna en el centroide (0,0) y grupo simétrico →
        ' mismo resultado que el cálculo anterior (CalcularFuerzaPilotes directo).
        Dim c = Contenedor({New Double() {-0.9, -0.9}, New Double() {0.9, -0.9},
                            New Double() {-0.9, 0.9}, New Double() {0.9, 0.9}})
        Dim td = c.TiposDado(0), d = c.Dados(0)
        Dim nuevo = PiloteService.FuerzasPilotesCombinacion(d, td, Combo(3000, 250, -80))
        Dim viejo = PiloteService.CalcularFuerzaPilotes(td.Pilotes, 3000, 250, -80)
        For i = 0 To nuevo.Length - 1
            Assert.AreEqual(viejo(i), nuevo(i), 1.0E-9)
        Next
    End Sub

    <TestMethod>
    Public Sub EvaluarDado_ReportaExcentricidad()
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}}, 3.0, 1.0)
        c.TiposDado(0).ColumnaX = 0.3
        c.TiposDado(0).ColumnaY = -0.1
        c.Dados(0).Combinaciones.Add(Combo(1000, 0, 0))
        Dim r = PiloteService.EvaluarDado(c.Dados(0), c.TiposDado(0), c.TiposPilote(0), c)
        Assert.AreEqual(0.3, r.Excentricidad_X, 1.0E-9)
        Assert.AreEqual(-0.1, r.Excentricidad_Y, 1.0E-9)
    End Sub

    ' ─── Punzonamiento con columna girada ──────────────────────────

    <TestMethod>
    Public Sub Punzonamiento_ColumnaGirada_CambiaPilotesDentroDelPerimetro()
        ' Columna alargada 1.6 × 0.3 m. Pilote en (0.9, 0):
        '  · columna alineada al dado: el pilote queda dentro del perímetro
        '    (|u| = 0.9 < (1.6 + d)/2) → no aporta Vu;
        '  · columna girada 90°: queda fuera (|v| = 0.9 > (0.3 + d)/2) → aporta.
        Dim td As New TipoDado With {.Espesor = 0.8, .Recubrimiento = 0.075, .Fc = 21}
        Dim r As New PiloteService.ResultadoDado()
        r.PorPilote.Add(New PiloteService.ResumenPilote With {.X_Local = 0.9, .Y_Local = 0, .Pu_Max = 800})
        Dim alineada = DadoChequeosService.EvaluarPunzonamientoEnPunto(td, r, 0, 0, 1.6, 0.3, 0)
        Dim girada = DadoChequeosService.EvaluarPunzonamientoEnPunto(td, r, 0, 0, 1.6, 0.3, 90)
        Assert.AreEqual(0, alineada.Vu_kN, 1.0E-9)
        Assert.AreEqual(800, girada.Vu_kN, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Punzonamiento_ColumnaExcentrica_PerimetroCentradoEnLaColumna()
        Dim td As New TipoDado With {.Espesor = 0.8, .Recubrimiento = 0.075, .Fc = 21}
        Dim r As New PiloteService.ResultadoDado()
        r.PorPilote.Add(New PiloteService.ResumenPilote With {.X_Local = 1.2, .Y_Local = 0, .Pu_Max = 500})
        ' Columna 0.4×0.4 en x = 1.0: el pilote está a 0.2 m de su centro → dentro.
        Dim rp = DadoChequeosService.EvaluarPunzonamientoEnPunto(td, r, 1.0, 0, 0.4, 0.4, 0)
        Assert.AreEqual(0, rp.Vu_kN, 1.0E-9)
    End Sub

    ' ─── STM ──────────────────────────────────────────────────────

    <TestMethod>
    Public Sub STM_NodoSuperiorEnLaColumna()
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}}, 3.0, 1.0)
        Dim td = c.TiposDado(0)
        td.ColumnaX = 0.4 : td.ColumnaY = 0.1
        c.Dados(0).Combinaciones.Add(Combo(1000, 0, 0))
        Dim rG = PiloteService.EvaluarDado(c.Dados(0), td, c.TiposPilote(0), c)
        Dim m = STMService.GenerarModelo(td, rG, c)
        Assert.AreEqual(0.4, m.NodoSuperior.X, 1.0E-9)
        Assert.AreEqual(0.1, m.NodoSuperior.Y, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub STM_AnchoDelPuntal_UsaElLadoDeLaColumnaGirada()
        ' Puntales en dirección x'. Columna 0.3 (X) × 1.0 (Y):
        '  alineada → lb = 0.3; girada 90° → lb = 1.0 → puntal más ancho.
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}}, 3.0, 1.0)
        Dim td = c.TiposDado(0)
        td.LadoColumna_X = 0.3 : td.LadoColumna_Y = 1.0
        c.Dados(0).Combinaciones.Add(Combo(1000, 0, 0))
        Dim rG = PiloteService.EvaluarDado(c.Dados(0), td, c.TiposPilote(0), c)
        Dim r0 = STMService.Evaluar(STMService.GenerarModelo(td, rG, c, 0), td)
        Dim r90 = STMService.Evaluar(STMService.GenerarModelo(td, rG, c, 90), td)
        Assert.IsTrue(r90.Modelo.Puntales(0).AnchoPuntal > r0.Modelo.Puntales(0).AnchoPuntal,
                      "Con la columna girada 90° el puntal en x' toma el lado largo de la columna.")
    End Sub

    ' ─── Ángulos y persistencia ────────────────────────────────────

    <TestMethod>
    Public Sub NormalizarAngulo_LlevaAlIntervalo()
        Assert.AreEqual(-90.0, DadoVM.NormalizarAngulo(270))
        Assert.AreEqual(180.0, DadoVM.NormalizarAngulo(-180))
        Assert.AreEqual(0.0, DadoVM.NormalizarAngulo(360))
        Assert.AreEqual(45.0, DadoVM.NormalizarAngulo(405))
        Assert.AreEqual(0.0, DadoVM.NormalizarAngulo(Double.NaN))
    End Sub

    <TestMethod>
    Public Sub AnguloColumnaRelativo_EsColumnaMenosDado()
        Dim d As New Dado With {.AnguloPlanta = 30}
        d.AnguloColumna = 75
        Assert.AreEqual(45.0, d.AnguloColumnaRelativo(), 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub RoundTrip_BinaryFormatter_ConservaGiroYPosicion()
        Dim c = Contenedor({New Double() {-1.0, 0}, New Double() {1.0, 0}})
        c.Dados(0).AnguloPlanta = 30
        c.Dados(0).AnguloColumna = 15
        c.TiposDado(0).ColumnaX = 0.25
        c.TiposDado(0).ColumnaY = -0.4
        Dim bf As New BinaryFormatter()
        Dim c2 As cPilotes
        Using ms As New MemoryStream()
            bf.Serialize(ms, c)
            ms.Position = 0
            c2 = DirectCast(bf.Deserialize(ms), cPilotes)
        End Using
        Assert.AreEqual(30.0, c2.Dados(0).AnguloPlanta, 1.0E-9)
        Assert.AreEqual(15.0, c2.Dados(0).AnguloColumna, 1.0E-9)
        Assert.AreEqual(0.25, c2.TiposDado(0).ColumnaX, 1.0E-9)
        Assert.AreEqual(-0.4, c2.TiposDado(0).ColumnaY, 1.0E-9)
    End Sub

End Class
