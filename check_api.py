"""Локальная проверка на исходном каталоге. Создаёт покупателя и два заказа."""
import json,uuid,urllib.request,urllib.error
def call(path,data=None,code=200,method=None):
    raw=json.dumps(data).encode() if data is not None else None
    headers={'Content-Type':'application/json'}
    if token:headers['Authorization']='Bearer '+token
    req=urllib.request.Request('http://localhost:5184/'+path,raw,headers,method=method)
    try:response=urllib.request.urlopen(req,timeout=10)
    except urllib.error.HTTPError as e:response=e
    body=response.read().decode()
    assert response.status==code,(path,response.status,body)
    print(path,code)
    return json.loads(body)
token=''
call('cart',code=401)
password=uuid.uuid4().hex
user=dict(login='test'+password[:8],password=password,repeat=password)
call('register',user)
token=call('login',user)['token']
call('admin/points',code=403)
call('cart/3',{'qty':4},409,'PUT')
call('favorites/1',method='PUT')
call('favorites/1',method='PUT')
assert len(call('favorites'))==1
call('cart/1',{'qty':1,'add':True,'move':True},method='PUT')
assert not call('favorites')
call('orders',dict(qty=1,address='Тест',expectedTotal=59900),400)
assert len(call('cart'))==1
call('orders',dict(qty=1,pointId=1,expectedTotal=59900))
assert not call('cart')
order=call('orders',dict(productId=2,qty=1,address='Тест',expectedTotal=60000))
assert call('orders/'+str(order['id']))[0]['unitPrice']==60000
assert len(call('orders'))==2
print('OK')
