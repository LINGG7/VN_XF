mergeInto(LibraryManager.library, {
  VNStoryEditorOpen: function (receiverPointer) {
    var receiver = UTF8ToString(receiverPointer);
    function send(method, value) {
      if (typeof SendMessage === 'function') SendMessage(receiver, method, value);
      else Module.SendMessage(receiver, method, value);
    }
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.json,.xlsx';
    input.onchange = function () {
      var file = input.files[0];
      if (!file) return;
      var reader = new FileReader();
      reader.onload = function () {
        send('ReceiveFile', JSON.stringify({
          name: file.name,
          data: String(reader.result).split(',')[1]
        }));
      };
      reader.onerror = function () { send('ReceiveFileError', '无法读取所选文件。'); };
      reader.readAsDataURL(file);
    };
    input.click();
  },

  VNStoryEditorDownload: function (fileNamePointer, bytes, size) {
    var download = document.createElement('a');
    var blob = new Blob([HEAPU8.slice(bytes, bytes + size)], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });
    var url = URL.createObjectURL(blob);
    download.href = url;
    download.download = UTF8ToString(fileNamePointer);
    document.body.appendChild(download);
    download.click();
    download.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }
});
