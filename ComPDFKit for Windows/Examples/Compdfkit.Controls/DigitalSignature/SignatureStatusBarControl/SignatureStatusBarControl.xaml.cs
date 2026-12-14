using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using ComPDFKit.Controls.Helper;
using ComPDFKit.DigitalSign;

namespace ComPDFKit.Controls.PDFControl
{
    public enum SignatureStatus
    {
        None,
        Valid,
        Invalid,
        MultiSig,
        Unknown,
    }

    internal static class SignatureStatusMapper
    {
        internal static SignatureStatus GetStatus(CPDFSignature signature)
        {
            switch (signature.GetSignState())
            {
                case CPDFSignState.SignSuccess:
                    return SignatureStatus.Valid;
                case CPDFSignState.SignUnknow:
                    return SignatureStatus.Unknown;
                default:
                    return SignatureStatus.Invalid;
            }
        }
    }

    public partial class SignatureStatusBarControl : UserControl, INotifyPropertyChanged
    {
        private string _messageString;
        public string MessageString
        {
            get => _messageString;
            set => UpdateProper(ref _messageString, value);
        }
        private string validString = LanguageHelper.SigManager.GetString("Text_SigValid");
        private string invalidString = LanguageHelper.SigManager.GetString("Text_SigInvalid");
        private string multiSigString = LanguageHelper.SigManager.GetString("Text_MultiSig");
        private string unknownString = LanguageHelper.SigManager.GetString("Text_SigUnknown");

        public event EventHandler OnViewSignatureButtonClicked;
        
        private SignatureStatus _status;
        public SignatureStatus Status
        {
            get => _status;
            set
            {
                _status = value;
                SetStatus(_status);
            }
        }

        public SignatureStatusBarControl()
        {
            InitializeComponent();
            DataContext = this;
        }
        
        private void SetStatus(SignatureStatus status)
        {
            ValidBorder.Visibility = Visibility.Collapsed;
            InvalidBorder.Visibility = Visibility.Collapsed;
            UnknownBorder.Visibility = Visibility.Collapsed;

            switch (status)
            {
                case SignatureStatus.None:
                    MessageString = "";
                    Visibility = Visibility.Collapsed;
                    break;
                case SignatureStatus.Valid:
                    ValidBorder.Visibility = Visibility.Visible;
                    Visibility = Visibility.Visible;
                    MessageString = validString;
                    break;
                case SignatureStatus.Invalid:
                    InvalidBorder.Visibility = Visibility.Visible;
                    Visibility = Visibility.Visible;
                    MessageString = invalidString;
                    break;
                case SignatureStatus.MultiSig:
                    Visibility = Visibility.Visible;
                    MessageString = multiSigString;
                    break;
                case SignatureStatus.Unknown:
                    UnknownBorder.Visibility = Visibility.Visible;
                    Visibility = Visibility.Visible;
                    MessageString = unknownString;
                    break;
            }
        }

        public void SetStatus(List<CPDFSignature> signatureList)
        {
            SignatureStatus status;
            if (signatureList.Count == 1)
            {
                status = SignatureStatusMapper.GetStatus(signatureList[0]);
            }
            else if (signatureList.Count > 1)
            {
                status = SignatureStatus.MultiSig;
            }
            else
            {
                status = SignatureStatus.None;
            }
            Status = status;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void UpdateProper<T>(ref T properValue,
            T newValue,
            [CallerMemberName] string properName = "")
        {
            if (object.Equals(properValue, newValue))
                return;

            properValue = newValue;
            OnPropertyChanged(properName);
        }

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "") =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));


        private void ButtonViewSignature_OnClick(object sender, RoutedEventArgs e)
        {
            OnViewSignatureButtonClicked?.Invoke(this,null);
        }
    }
}
