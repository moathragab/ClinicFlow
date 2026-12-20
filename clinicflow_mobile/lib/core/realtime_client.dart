import 'dart:async';
import 'dart:convert';
import 'package:web_socket_channel/web_socket_channel.dart';
import 'api_client.dart';

class ClinicRealtimeClient {
  static const String _recordSep = '\u001e';
  static const List<int> _retryDelaysSec = [2, 5, 10, 20, 30];

  final ClinicApiClient api;
  final void Function() onPulseChanged;
  final void Function() onAppointmentUpdated;
  final void Function() onMedicalRecordUpdated;
  final void Function() onNotificationReceived;
  final void Function() onDirectoryChanged;

  WebSocketChannel? _channel;
  StreamSubscription<dynamic>? _sub;
  Timer? _reconnectTimer;
  int _generation = 0;
  int _retryCount = 0;
  bool _disposed = false;
  bool _started = false;
  String _buffer = '';

  ClinicRealtimeClient({
    required this.api,
    required this.onPulseChanged,
    required this.onAppointmentUpdated,
    required this.onMedicalRecordUpdated,
    required this.onNotificationReceived,
    required this.onDirectoryChanged,
  });

  bool get isConnected => _channel != null;

  void startOrReconnect() {
    if (_disposed || !api.supportsRealtime) return;
    _started = true;
    _retryCount = 0;
    _reconnectTimer?.cancel();
    _generation++;
    unawaited(_connect(_generation));
  }

  void dispose() {
    _disposed = true;
    _started = false;
    _generation++;
    _reconnectTimer?.cancel();
    _closeActiveSocket();
  }

  void _closeActiveSocket() {
    _buffer = '';
    unawaited(_sub?.cancel());
    _sub = null;
    try {
      _channel?.sink.close();
    } catch (_) {}
    _channel = null;
  }

  Future<void> _connect(int gen) async {
    _closeActiveSocket();
    if (_disposed || !_started || gen != _generation) return;

    try {
      final wsUri = await api.buildSignalRWebSocketUri();
      if (_disposed || !_started || gen != _generation || wsUri == null) {
        _scheduleReconnect(gen);
        return;
      }

      final channel = WebSocketChannel.connect(wsUri);
      await channel.ready;
      if (_disposed || !_started || gen != _generation) {
        try {
          await channel.sink.close();
        } catch (_) {}
        return;
      }

      _channel = channel;
      _retryCount = 0;
      channel.sink.add('{"protocol":"json","version":1}$_recordSep');

      _sub = channel.stream.listen(
        (dynamic event) => _handleChunk(channel, event),
        onError: (_) => _handleDisconnect(gen),
        onDone: () => _handleDisconnect(gen),
        cancelOnError: true,
      );
    } catch (_) {
      _handleDisconnect(gen);
    }
  }

  void _handleChunk(WebSocketChannel channel, dynamic event) {
    if (event is! String) return;
    _buffer += event;
    final parts = _buffer.split(_recordSep);
    _buffer = parts.removeLast();

    for (final raw in parts) {
      final trimmed = raw.trim();
      if (trimmed.isEmpty) continue;
      try {
        final msg = jsonDecode(trimmed);
        if (msg is! Map<String, dynamic>) continue;
        final type = msg['type'];
        if (type == 6) {
          channel.sink.add('{"type":6}$_recordSep');
          continue;
        }
        if (type == 7) {
          _closeActiveSocket();
          return;
        }
        if (type == 1) {
          final target = msg['target']?.toString();
          switch (target) {
            case 'ClinicPulseChanged':
              onPulseChanged();
              break;
            case 'AppointmentUpdated':
              onAppointmentUpdated();
              break;
            case 'MedicalRecordUpdated':
              onMedicalRecordUpdated();
              break;
            case 'NotificationReceived':
              onNotificationReceived();
              break;
            case 'DirectoryChanged':
              onDirectoryChanged();
              break;
          }
        }
      } catch (_) {
        // Ignore malformed frame
      }
    }
  }

  void _handleDisconnect(int gen) {
    if (_disposed || !_started || gen != _generation) return;
    _closeActiveSocket();
    _scheduleReconnect(gen);
  }

  void _scheduleReconnect(int gen) {
    if (_disposed || !_started || gen != _generation) return;
    _reconnectTimer?.cancel();
    final idx = _retryCount.clamp(0, _retryDelaysSec.length - 1);
    final delay = Duration(seconds: _retryDelaysSec[idx]);
    _retryCount++;
    _reconnectTimer = Timer(delay, () {
      if (_disposed || !_started || gen != _generation) return;
      unawaited(_connect(gen));
    });
  }
}
