Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

<TestClass>
Public Class ChromeSeguroTests

    ''' <summary>Rueda hacia abajo = −120 (&amp;HFF88): CShort desbordaba.</summary>
    <TestMethod>
    Public Sub DeltaRueda_ArribaYAbajo()
        Assert.AreEqual(120, ChromeSeguro.DeltaRueda(New IntPtr(&H780000L)))
        Assert.AreEqual(-120, ChromeSeguro.DeltaRueda(New IntPtr(&HFF880000L)))
        Assert.AreEqual(-120, ChromeSeguro.DeltaRueda(New IntPtr(-7864320L)))
    End Sub

    <TestMethod>
    Public Sub A32Bits_ConservaLaPosicion()
        Assert.AreEqual(&H7302BCL, ChromeSeguro.A32Bits(&H1007302BCL))
        ' Monitor a la izquierda o arriba: coordenadas negativas.
        Assert.AreEqual(-5L, ChromeSeguro.A32Bits(&HFFFFFFFBL))
        Assert.AreEqual(-5L, ChromeSeguro.A32Bits(-5L))
    End Sub

End Class
