Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>Las columnas de Tabla_Info_EBorde (Designer) coinciden con ColEB, que usan guardar y mostrar.</summary>
<TestClass>
Public Class InfoMurosColumnasEBTests

    <TestMethod>
    Public Sub ColumnasDelDesignerCoincidenConColEB()
        Using f As New Form_06_00_PagInfoMuros()
            Dim dgv = CType(f.GetType().GetField("_Tabla_Info_EBorde", Reflection.BindingFlags.NonPublic Or Reflection.BindingFlags.Instance).GetValue(f), Windows.Forms.DataGridView)
            Assert.IsNull(Form_06_00_PagInfoMuros.VerificarColumnasEB(dgv))
        End Using
    End Sub

    <TestMethod>
    Public Sub ElBloqueDerechoEsElIzquierdoDesplazado()
        Assert.AreEqual(Form_06_00_PagInfoMuros.ColEB.D_Tipo - Form_06_00_PagInfoMuros.ColEB.I_Tipo, Form_06_00_PagInfoMuros.ColEB.D_Lh - Form_06_00_PagInfoMuros.ColEB.I_Lh)
        Assert.AreEqual(8, Form_06_00_PagInfoMuros.ColEB.D_B10 - Form_06_00_PagInfoMuros.ColEB.D_B2 + 1, "ocho diámetros de barra")
    End Sub

End Class
