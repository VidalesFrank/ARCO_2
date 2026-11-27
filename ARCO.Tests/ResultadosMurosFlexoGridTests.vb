Imports System.Collections.Generic
Imports System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Tabla de flexo-compresión de Resultados Muros con un muro real: las
''' columnas "C/D Diagrama Int." y "Factor definitivo" se crean en el Load y se
''' llenan en SelectedIndexChanged. El smoke test solo instancia; esto ejercita
''' el llenado y comprueba que el Estado sale del factor definitivo.
''' </summary>
<TestClass>
Public Class ResultadosMurosFlexoGridTests

    Private Shared Function Seccion(piso As String, colT As Single, reqT As Single, diT As Single) As SeccionMuro
        Return New SeccionMuro With {
            .Name = "MT1", .Piso = piso, .fc = 28, .tw_Planos = 0.2F, .Lw_Planos = 3,
            .Cuantia_Top_Col = colT, .Cuantia_Top_Req = reqT, .Factor_Demanda_Flexo_Top = diT,
            .Cuantia_Bot_Col = colT, .Cuantia_Bot_Req = reqT, .Factor_Demanda_Flexo_Bot = diT,
            .F_Cortante = 1.5F
        }
    End Function

    <TestMethod>
    Public Sub TablaFlexo_MuestraLasDosLecturasYDecideConElDefinitivo()
        Dim proyecto = Form_00_PaginaPrincipal.proyecto
        Dim muro As New Muro With {.Name = "MT1", .Label = "MT1",
            .Lista_Secciones = New List(Of SeccionMuro) From {
                Seccion("P1", 0.3F, 0.5F, 1.1F),    ' ρ 0.60 no cumple · DI 1.10 cumple → 1.10 Cumple
                Seccion("P2", 0.3F, 0.5F, 0.7F)     ' ρ 0.60 · DI 0.70 → ninguno → 0.70 No cumple
            }}
        proyecto.Elementos.Muros.Lista_Muros.Add(muro)
        Dim f As New Form_06_01_ResultadosMuros()
        Try
            ' Mismo orden que Form_06_PagMuros / Form_06_00_PagInfoMuros: el combo
            ' se asigna ANTES de Show(), así que SelectedIndexChanged corre antes
            ' del Load (ahí estaba el NullReference de _colFlexDI).
            Dim combo = CType(f.Controls.Find("Combo_Elementos", True).Single(), ComboBox)
            combo.Items.Add("MT1")
            combo.Text = "MT1"

            f.ShowInTaskbar = False
            f.Opacity = 0
            f.Show()
            Application.DoEvents()

            Dim g = CType(f.Controls.Find("Tabla_Result_Flexo", True).Single(), DataGridView)
            Dim cols = g.Columns.Cast(Of DataGridViewColumn)().Select(Function(c) c.HeaderText.Trim()).ToList()
            Dim iRel = cols.IndexOf("ρcol / ρreq")
            Dim iDI = cols.IndexOf("C/D Diagrama Int.")
            Dim iDef = cols.IndexOf("Factor definitivo")
            Dim iEst = cols.Count - 1
            Assert.IsTrue(iRel >= 0 AndAlso iDI = iRel + 1 AndAlso iDef = iDI + 1 AndAlso iEst = iDef + 1,
                          "Orden esperado: ρcol/ρreq | C/D Diagrama | Factor definitivo | Estado. Hay: " & String.Join(" | ", cols))

            ' Fila 0 = P1 Top, fila 2 = P2 Top
            Assert.AreEqual("0.60", CStr(g.Rows(0).Cells(iRel).Value))
            Assert.AreEqual("1.10", CStr(g.Rows(0).Cells(iDI).Value))
            Assert.AreEqual("1.10", CStr(g.Rows(0).Cells(iDef).Value))
            Assert.AreEqual("Cumple", CStr(g.Rows(0).Cells(iEst).Value))

            ' Semáforo en las tres lecturas: ρ 0.60 en rojo, DI 1.10 en verde.
            Dim rojo = System.Drawing.Color.FromArgb(255, 199, 206)
            Dim verde = System.Drawing.Color.FromArgb(198, 239, 206)
            Assert.AreEqual(rojo.ToArgb(), g.Rows(0).Cells(iRel).Style.BackColor.ToArgb(), "ρcol/ρreq 0.60 debe ir en rojo")
            Assert.AreEqual(verde.ToArgb(), g.Rows(0).Cells(iDI).Style.BackColor.ToArgb(), "C/D DI 1.10 debe ir en verde")
            Assert.AreEqual(verde.ToArgb(), g.Rows(0).Cells(iDef).Style.BackColor.ToArgb())

            Assert.AreEqual("0.70", CStr(g.Rows(2).Cells(iDef).Value))
            Assert.AreEqual(rojo.ToArgb(), g.Rows(2).Cells(iDI).Style.BackColor.ToArgb())
            Assert.AreEqual("No cumple", CStr(g.Rows(2).Cells(iEst).Value))

            ' F_Flexo_* guarda el definitivo (lo leen Proyecto Completo y Revisión).
            Assert.AreEqual(1.1F, muro.Lista_Secciones(0).F_Flexo_Top, 0.0001F)
        Finally
            f.Close()
            f.Dispose()
            proyecto.Elementos.Muros.Lista_Muros.Remove(muro)
        End Try
    End Sub

End Class
